using Liturg.Modules.Account.Application;
using Liturg.Modules.Backoffice.Application;
using Liturg.Modules.Backoffice.Domain;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Backoffice;

public sealed class BackofficeAuthUseCasesTests
{
  private sealed class FakeIdentityService : IBackofficeIdentityService
  {
    public Result<BackofficeOperatorIdentity> VerifyResult { get; set; } =
      Result.Failure<BackofficeOperatorIdentity>(BackofficeErrors.InvalidCredentials);

    public Result<BackofficeOperatorIdentity> LookupResult { get; set; } =
      Result.Failure<BackofficeOperatorIdentity>(BackofficeErrors.InvalidRefreshToken);

    public Result<BootstrapAdminResult> BootstrapResult { get; set; } =
      Result.Success(new BootstrapAdminResult(BootstrapAdminOutcome.Skipped, null));

    public Task<Result<BackofficeOperatorIdentity>> VerifyAdminCredentialsAsync(
      string email,
      string password,
      CancellationToken cancellationToken) =>
      Task.FromResult(VerifyResult);

    public Task<Result<BackofficeOperatorIdentity>> FindOperatorByIdAsync(
      Guid userId,
      CancellationToken cancellationToken) =>
      Task.FromResult(LookupResult);

    public Task<Result<BootstrapAdminResult>> EnsureBootstrapAdminAsync(
      string? email,
      string? password,
      string? displayName,
      CancellationToken cancellationToken) =>
      Task.FromResult(BootstrapResult);
  }

  private sealed class FakeTokenIssuer : IBackofficeTokenIssuer
  {
    private int _seq;

    public BackofficeTokenPair IssueTokenPair(Guid userId, string email, string displayName, string role)
    {
      _seq++;
      return new BackofficeTokenPair($"jwt-{role}-{_seq}", $"refresh-{_seq}", 900, 7);
    }

    public string HashRefreshToken(string refreshToken) => $"HASH:{refreshToken}";
  }

  private sealed class InMemoryRefreshTokenRepository : IBackofficeRefreshTokenRepository
  {
    public Dictionary<string, (Guid UserId, DateTimeOffset ExpiresAtUtc, bool Revoked)> Tokens { get; } = new();
    public int RevokeAllCalls { get; private set; }

    public Task StoreAsync(Guid userId, string tokenHash, DateTimeOffset expiresAtUtc, CancellationToken cancellationToken)
    {
      Tokens[tokenHash] = (userId, expiresAtUtc, false);
      return Task.CompletedTask;
    }

    public Task<Guid?> FindUserIdByValidHashAsync(string tokenHash, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
      if (Tokens.TryGetValue(tokenHash, out var entry) && !entry.Revoked && entry.ExpiresAtUtc > nowUtc)
      {
        return Task.FromResult<Guid?>(entry.UserId);
      }

      return Task.FromResult<Guid?>(null);
    }

    public Task<bool> RevokeByHashAsync(string tokenHash, CancellationToken cancellationToken)
    {
      if (Tokens.TryGetValue(tokenHash, out var entry) && !entry.Revoked)
      {
        Tokens[tokenHash] = (entry.UserId, entry.ExpiresAtUtc, true);
        return Task.FromResult(true);
      }

      return Task.FromResult(false);
    }

    public Task<int> RevokeAllForUserAsync(Guid userId, CancellationToken cancellationToken)
    {
      RevokeAllCalls++;
      var count = 0;
      foreach (var key in Tokens.Keys.ToList())
      {
        var entry = Tokens[key];
        if (entry.UserId == userId && !entry.Revoked)
        {
          Tokens[key] = (entry.UserId, entry.ExpiresAtUtc, true);
          count++;
        }
      }

      return Task.FromResult(count);
    }
  }

  private sealed class InMemoryAuditLogRepository : IAdminAuditLogRepository
  {
    public List<AdminAuditLog> Entries { get; } = [];

    public Task AddAsync(AdminAuditLog entry, CancellationToken cancellationToken)
    {
      Entries.Add(entry);
      return Task.CompletedTask;
    }

    public Task<AdminAuditLogPage> QueryAsync(AdminAuditLogQueryFilter filter, CancellationToken cancellationToken)
    {
      var ordered = Entries.OrderByDescending(e => e.OccurredAtUtc).ToList();
      var page = ordered.Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).ToList();
      return Task.FromResult(new AdminAuditLogPage(page, ordered.Count));
    }
  }

  [Fact]
  public async Task SignIn_succeeds_for_admin_stores_refresh_and_records_audit()
  {
    var userId = Guid.NewGuid();
    var identity = new FakeIdentityService
    {
      VerifyResult = Result.Success(new BackofficeOperatorIdentity(userId, "admin@liturg.app", "Admin", "Admin", false))
    };
    var tokens = new FakeTokenIssuer();
    var refreshRepo = new InMemoryRefreshTokenRepository();
    var auditRepo = new InMemoryAuditLogRepository();

    var useCase = new SignInBackofficeOperator(identity, tokens, refreshRepo, auditRepo);
    var result = await useCase.ExecuteAsync("admin@liturg.app", "SenhaForte123", "10.0.0.1", CancellationToken.None);

    Assert.True(result.IsSuccess);
    Assert.Equal("Admin", result.Value.Operator.Role);
    Assert.Single(refreshRepo.Tokens);
    Assert.Single(auditRepo.Entries);
    Assert.Equal("auth.login.succeeded", auditRepo.Entries[0].Action);
    Assert.Equal("10.0.0.1", auditRepo.Entries[0].IpAddress);
  }

  [Fact]
  public async Task SignIn_records_denied_audit_when_forbidden()
  {
    var identity = new FakeIdentityService
    {
      VerifyResult = Result.Failure<BackofficeOperatorIdentity>(BackofficeErrors.InsufficientRole)
    };
    var useCase = new SignInBackofficeOperator(
      identity,
      new FakeTokenIssuer(),
      new InMemoryRefreshTokenRepository(),
      new InMemoryAuditLogRepository());

    var auditRepo = new InMemoryAuditLogRepository();
    useCase = new SignInBackofficeOperator(identity, new FakeTokenIssuer(), new InMemoryRefreshTokenRepository(), auditRepo);

    var result = await useCase.ExecuteAsync("user@liturg.app", "SenhaForte123", "10.0.0.2", CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.Forbidden, result.Error.ErrorType);
    Assert.Single(auditRepo.Entries);
    Assert.Equal("auth.login.denied", auditRepo.Entries[0].Action);
  }

  [Fact]
  public async Task Refresh_revokes_all_tokens_and_fails_when_operator_suspended()
  {
    var userId = Guid.NewGuid();
    var identity = new FakeIdentityService
    {
      LookupResult = Result.Success(new BackofficeOperatorIdentity(userId, "sup@liturg.app", "Suporte", "Support", true))
    };
    var tokens = new FakeTokenIssuer();
    var refreshRepo = new InMemoryRefreshTokenRepository();
    await refreshRepo.StoreAsync(userId, tokens.HashRefreshToken("rt-1"), DateTimeOffset.UtcNow.AddDays(5), CancellationToken.None);

    var useCase = new RefreshBackofficeSession(identity, tokens, refreshRepo);
    var result = await useCase.ExecuteAsync("rt-1", CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal(BackofficeErrors.OperatorSuspended.Code, result.Error.Code);
    Assert.Equal(1, refreshRepo.RevokeAllCalls);
  }

  [Fact]
  public async Task Refresh_revokes_all_tokens_and_fails_when_operator_demoted_to_user()
  {
    var userId = Guid.NewGuid();
    var identity = new FakeIdentityService
    {
      LookupResult = Result.Success(new BackofficeOperatorIdentity(userId, "old@liturg.app", "ExAdmin", "User", false))
    };
    var tokens = new FakeTokenIssuer();
    var refreshRepo = new InMemoryRefreshTokenRepository();
    await refreshRepo.StoreAsync(userId, tokens.HashRefreshToken("rt-1"), DateTimeOffset.UtcNow.AddDays(5), CancellationToken.None);

    var useCase = new RefreshBackofficeSession(identity, tokens, refreshRepo);
    var result = await useCase.ExecuteAsync("rt-1", CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal(BackofficeErrors.InsufficientRole.Code, result.Error.Code);
    Assert.Equal(1, refreshRepo.RevokeAllCalls);
  }

  [Fact]
  public async Task AuditedExecutor_rejects_empty_reason_without_running_action()
  {
    var auditRepo = new InMemoryAuditLogRepository();
    var executor = new AuditedAdminActionExecutor(auditRepo);
    var executed = false;

    var result = await executor.ExecuteAsync(
      new AdminAuditContext(Guid.NewGuid(), "admin@liturg.app", "user.suspend", "User", "123", ""),
      _ =>
      {
        executed = true;
        return Task.FromResult(Result.Success("ok"));
      },
      CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal(BackofficeErrors.AuditReasonRequired.Code, result.Error.Code);
    Assert.False(executed);
    Assert.Empty(auditRepo.Entries);
  }

  [Fact]
  public async Task AuditedExecutor_records_audit_only_when_action_succeeds()
  {
    var auditRepo = new InMemoryAuditLogRepository();
    var executor = new AuditedAdminActionExecutor(auditRepo);

    var failed = await executor.ExecuteAsync(
      new AdminAuditContext(Guid.NewGuid(), "admin@liturg.app", "user.suspend", "User", "123", "Fraude confirmada"),
      _ => Task.FromResult(Result.Failure<string>(new Error("test.fail", "Falha", ErrorType.Conflict))),
      CancellationToken.None);

    Assert.True(failed.IsFailure);
    Assert.Empty(auditRepo.Entries);

    var succeeded = await executor.ExecuteAsync(
      new AdminAuditContext(Guid.NewGuid(), "admin@liturg.app", "user.suspend", "User", "123", "Fraude confirmada"),
      _ => Task.FromResult(Result.Success("done")),
      CancellationToken.None);

    Assert.True(succeeded.IsSuccess);
    Assert.Single(auditRepo.Entries);
    Assert.Equal("Fraude confirmada", auditRepo.Entries[0].Reason);
  }

  [Fact]
  public async Task BootstrapAdmin_records_audit_when_created_or_promoted_and_skips_when_already_admin()
  {
    var userId = Guid.NewGuid();
    var identity = new FakeIdentityService
    {
      BootstrapResult = Result.Success(
        new BootstrapAdminResult(
          BootstrapAdminOutcome.Created,
          new BackofficeOperatorIdentity(userId, "root@liturg.app", "Admin", "Admin", false)))
    };
    var auditRepo = new InMemoryAuditLogRepository();
    var useCase = new BootstrapBackofficeAdmin(identity, auditRepo);

    var created = await useCase.ExecuteAsync("root@liturg.app", "SenhaForte123", "Admin", CancellationToken.None);
    Assert.True(created.IsSuccess);
    Assert.Single(auditRepo.Entries);
    Assert.Equal("admin.bootstrap.created", auditRepo.Entries[0].Action);

    identity.BootstrapResult = Result.Success(
      new BootstrapAdminResult(
        BootstrapAdminOutcome.AlreadyAdmin,
        new BackofficeOperatorIdentity(userId, "root@liturg.app", "Admin", "Admin", false)));

    var already = await useCase.ExecuteAsync("root@liturg.app", "SenhaForte123", "Admin", CancellationToken.None);
    Assert.True(already.IsSuccess);
    Assert.Single(auditRepo.Entries);
  }
}
