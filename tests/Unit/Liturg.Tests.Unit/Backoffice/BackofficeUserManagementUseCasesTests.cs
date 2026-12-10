using Liturg.Modules.Account.Application;
using Liturg.Modules.Assistant.Application.Chat;
using Liturg.Modules.Backoffice.Application;
using Liturg.Modules.Backoffice.Application.Audit;
using Liturg.Modules.Backoffice.Application.Users;
using Liturg.Modules.Backoffice.Domain;
using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Backoffice;

/// <summary>
/// Testes unitários dos casos de uso da Fase 3 do Backoffice (gestão de usuários, cotas, assinaturas e auditoria).
/// </summary>
public sealed class BackofficeUserManagementUseCasesTests
{
  [Fact]
  public async Task SuspendAdminUser_blocks_self_suspension_and_requires_reason_for_others()
  {
    var actorId = Guid.NewGuid();
    var targetId = Guid.NewGuid();
    var accountStub = new StubAccountAdminService(targetId);
    var backofficeTokens = new StubBackofficeRefreshTokens();
    var auditRepo = new InMemoryAuditRepo();
    var executor = new AuditedAdminActionExecutor(auditRepo);

    var command = new SuspendAdminUserCommand(accountStub, backofficeTokens, executor);

    // Auto-suspensão bloqueada (422 Conflict).
    var self = await command.ExecuteAsync(actorId, "admin@liturg.app", actorId, "Teste", "127.0.0.1", CancellationToken.None);
    Assert.True(self.IsFailure);
    Assert.Equal(BackofficeErrors.CannotModifyOwnAccount.Code, self.Error.Code);
    Assert.Empty(auditRepo.Entries);

    // Motivo vazio bloqueado antes de chamar Account.
    var noReason = await command.ExecuteAsync(actorId, "admin@liturg.app", targetId, "  ", "127.0.0.1", CancellationToken.None);
    Assert.True(noReason.IsFailure);
    Assert.Equal(BackofficeErrors.AuditReasonRequired.Code, noReason.Error.Code);
    Assert.Empty(auditRepo.Entries);

    // Suspensão válida revoga tokens do Backoffice e grava auditoria.
    var ok = await command.ExecuteAsync(actorId, "admin@liturg.app", targetId, "Fraude confirmada", "127.0.0.1", CancellationToken.None);
    Assert.True(ok.IsSuccess);
    Assert.Equal(1, backofficeTokens.RevokeCalls);
    Assert.Single(auditRepo.Entries);
    Assert.Equal("user.suspend", auditRepo.Entries[0].Action);
    Assert.Equal(targetId.ToString(), auditRepo.Entries[0].TargetId);
  }

  [Fact]
  public async Task ChangeAdminUserRole_blocks_self_change_and_revokes_backoffice_tokens_on_demotion_to_user()
  {
    var actorId = Guid.NewGuid();
    var targetId = Guid.NewGuid();
    var accountStub = new StubAccountAdminService(targetId);
    var backofficeTokens = new StubBackofficeRefreshTokens();
    var auditRepo = new InMemoryAuditRepo();
    var executor = new AuditedAdminActionExecutor(auditRepo);

    var command = new ChangeAdminUserRoleCommand(accountStub, backofficeTokens, executor);

    var self = await command.ExecuteAsync(actorId, "admin@liturg.app", actorId, "Support", "Teste", "127.0.0.1", CancellationToken.None);
    Assert.True(self.IsFailure);
    Assert.Equal(BackofficeErrors.CannotModifyOwnAccount.Code, self.Error.Code);

    var demoted = await command.ExecuteAsync(actorId, "admin@liturg.app", targetId, "User", "Fim do período de suporte", "127.0.0.1", CancellationToken.None);
    Assert.True(demoted.IsSuccess);
    Assert.Equal(1, backofficeTokens.RevokeCalls);
    Assert.Single(auditRepo.Entries);
    Assert.Equal("user.role.change", auditRepo.Entries[0].Action);
  }

  [Fact]
  public async Task ListAdminAuditLogs_validates_pagination_and_date_range()
  {
    var auditRepo = new InMemoryAuditRepo();
    var query = new ListAdminAuditLogsQuery(auditRepo);

    var badPage = await query.ExecuteAsync(new ListAdminAuditLogsFilter(Page: 0, PageSize: 20), CancellationToken.None);
    Assert.True(badPage.IsFailure);
    Assert.Equal(BackofficeErrors.InvalidQueryFilter.Code, badPage.Error.Code);

    var now = DateTimeOffset.UtcNow;
    var badRange = await query.ExecuteAsync(
      new ListAdminAuditLogsFilter(FromUtc: now, ToUtc: now.AddMinutes(-10)),
      CancellationToken.None);
    Assert.True(badRange.IsFailure);
    Assert.Equal(BackofficeErrors.InvalidQueryFilter.Code, badRange.Error.Code);
  }

  [Fact]
  public async Task ReconcileAdminUserSubscription_requires_reason_and_records_audit_log()
  {
    var actorId = Guid.NewGuid();
    var targetId = Guid.NewGuid();
    var accountStub = new StubAccountAdminService(targetId);
    var subscriptionStub = new StubSubscriptionAdminService(targetId);
    var auditRepo = new InMemoryAuditRepo();
    var executor = new AuditedAdminActionExecutor(auditRepo);

    var command = new ReconcileAdminUserSubscriptionCommand(accountStub, subscriptionStub, executor);

    var noReason = await command.ExecuteAsync(actorId, "suporte@liturg.app", targetId, "  ", "127.0.0.1", CancellationToken.None);
    Assert.True(noReason.IsFailure);
    Assert.Equal(BackofficeErrors.AuditReasonRequired.Code, noReason.Error.Code);
    Assert.Empty(auditRepo.Entries);

    var ok = await command.ExecuteAsync(actorId, "suporte@liturg.app", targetId, "Chamado #501 divergência Stripe", "127.0.0.1", CancellationToken.None);
    Assert.True(ok.IsSuccess);
    Assert.Equal(1, subscriptionStub.ReconcileCalls);
    Assert.Single(auditRepo.Entries);
    Assert.Equal("user.subscription.reconcile", auditRepo.Entries[0].Action);
    Assert.Equal("Subscription", auditRepo.Entries[0].TargetType);
    Assert.Equal(targetId.ToString(), auditRepo.Entries[0].TargetId);
  }

  private sealed class StubSubscriptionAdminService(Guid targetId) : ISubscriptionAdminService
  {
    public int ReconcileCalls { get; private set; }

    public Task<Result<IReadOnlyDictionary<Guid, SubscriptionAdminSummary>>> GetLatestByUserIdsAsync(
      IReadOnlyCollection<Guid> userIds,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success<IReadOnlyDictionary<Guid, SubscriptionAdminSummary>>(new Dictionary<Guid, SubscriptionAdminSummary>()));

    public Task<Result<SubscriptionUserFilterMatch>> FindUserIdsByFilterAsync(
      string? subscriptionStatus,
      string? provider,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(new SubscriptionUserFilterMatch(false, [])));

    public Task<Result<SubscriptionAdminDetail>> GetUserSubscriptionDetailAsync(
      Guid userId,
      int webhookLimit = 20,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(new SubscriptionAdminDetail(null, [], "cus_stub_1")));

    public Task<Result<SubscriptionAdminSummary>> ApplyManualOverrideAsync(
      Guid userId,
      ManualSubscriptionOverrideRequest request,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(new SubscriptionAdminSummary(
        Guid.NewGuid(), targetId, true, "manual_courtesy", "Active", "Manual", "manual:1", DateTimeOffset.UtcNow.AddDays(30), DateTimeOffset.UtcNow)));

    public Task<Result<SubscriptionAdminSummary>> ReconcileSubscriptionAsync(
      Guid userId,
      CancellationToken cancellationToken = default)
    {
      ReconcileCalls++;
      return Task.FromResult(Result.Success(new SubscriptionAdminSummary(
        Guid.NewGuid(), userId, true, "liturg_mensal", "Active", "Stripe", "sub_reconciled_1", DateTimeOffset.UtcNow.AddDays(30), DateTimeOffset.UtcNow)));
    }
  }

  private sealed class StubAccountAdminService(Guid targetId) : IAccountAdminService
  {
    public Task<Result<AccountAdminUserPage>> ListUsersAsync(AccountAdminListQuery query, CancellationToken ct) =>
      Task.FromResult(Result.Success(new AccountAdminUserPage([], query.Page, query.PageSize, 0)));

    public Task<Result<AccountAdminUserDetail>> GetUserDetailAsync(Guid userId, CancellationToken ct) =>
      Task.FromResult(Result.Success(new AccountAdminUserDetail(
        targetId, "alvo@liturg.app", "Alvo", true, "Active", "Support",
        DateTimeOffset.UtcNow, null, null, null, [], 1, 2, 3, 4)));

    public Task<Result<AccountAdminLifecycleResult>> SuspendUserAsync(Guid userId, string reason, CancellationToken ct) =>
      Task.FromResult(Result.Success(new AccountAdminLifecycleResult(
        userId, "alvo@liturg.app", "Suspended", DateTimeOffset.UtcNow, reason, 1)));

    public Task<Result<AccountAdminLifecycleResult>> ReactivateUserAsync(Guid userId, CancellationToken ct) =>
      Task.FromResult(Result.Success(new AccountAdminLifecycleResult(
        userId, "alvo@liturg.app", "Active", null, null, 0)));

    public Task<Result<int>> RevokeUserSessionsAsync(Guid userId, CancellationToken ct) =>
      Task.FromResult(Result.Success(2));

    public Task<Result<AccountAdminRoleChangeResult>> ChangeUserRoleAsync(Guid userId, string newRole, CancellationToken ct) =>
      Task.FromResult(Result.Success(new AccountAdminRoleChangeResult(userId, "alvo@liturg.app", "Support", newRole)));
  }

  private sealed class StubBackofficeRefreshTokens : IBackofficeRefreshTokenRepository
  {
    public int RevokeCalls { get; private set; }
    public Task StoreAsync(Guid userId, string tokenHash, DateTimeOffset expiresAtUtc, CancellationToken ct) => Task.CompletedTask;
    public Task<Guid?> FindUserIdByValidHashAsync(string tokenHash, DateTimeOffset nowUtc, CancellationToken ct) => Task.FromResult<Guid?>(null);
    public Task<bool> RevokeByHashAsync(string tokenHash, CancellationToken ct) => Task.FromResult(true);
    public Task<int> RevokeAllForUserAsync(Guid userId, CancellationToken ct)
    {
      RevokeCalls++;
      return Task.FromResult(1);
    }
  }

  private sealed class InMemoryAuditRepo : IAdminAuditLogRepository
  {
    public List<AdminAuditLog> Entries { get; } = [];
    public Task AddAsync(AdminAuditLog entry, CancellationToken ct)
    {
      Entries.Add(entry);
      return Task.CompletedTask;
    }

    public Task<AdminAuditLogPage> QueryAsync(AdminAuditLogQueryFilter filter, CancellationToken ct) =>
      Task.FromResult(new AdminAuditLogPage(Entries, Entries.Count));
  }
}
