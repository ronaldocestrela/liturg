using Liturg.Modules.Account.Application;
using Liturg.Modules.Account.Domain;
using Liturg.Modules.Account.Infrastructure.Security;
using Liturg.SharedKernel;
using Microsoft.Extensions.Options;

namespace Liturg.Tests.Unit.Account;

/// <summary>
/// Testes unitários das transições de ciclo de vida, bloqueio de contas suspensas e revogação global de refresh tokens (ADR-0043).
/// </summary>
public sealed class AccountLifecycleTests
{
  private static readonly DateTimeOffset FixedNow = new(2026, 12, 9, 11, 0, 0, TimeSpan.Zero);

  /// <summary>
  /// Garante transições válidas e inválidas de suspensão, reativação, papel e último login em AccountUser.
  /// </summary>
  [Fact]
  public void AccountUser_enforces_suspend_and_reactivate_state_transitions()
  {
    var user = new AccountUser(
      Guid.NewGuid(),
      "fiel@liturg.test",
      "Fiel",
      "hash",
      CreatedAtUtc: FixedNow);

    Assert.Equal(AccountStatus.Active, user.Status);
    Assert.Equal(AccountRole.User, user.Role);
    Assert.False(user.IsSuspended);

    var emptyReason = user.Suspend("   ", FixedNow.AddMinutes(5));
    Assert.True(emptyReason.IsFailure);
    Assert.Equal(AccountErrors.SuspensionReasonRequired.Code, emptyReason.Error.Code);

    var tooLongReason = user.Suspend(new string('a', 501), FixedNow.AddMinutes(5));
    Assert.True(tooLongReason.IsFailure);
    Assert.Equal(AccountErrors.SuspensionReasonTooLong.Code, tooLongReason.Error.Code);

    var suspended = user.Suspend("  Uso indevido confirmado  ", FixedNow.AddMinutes(10));
    Assert.True(suspended.IsSuccess);
    Assert.True(suspended.Value.IsSuspended);
    Assert.Equal(AccountStatus.Suspended, suspended.Value.Status);
    Assert.Equal(FixedNow.AddMinutes(10), suspended.Value.SuspendedAtUtc);
    Assert.Equal("Uso indevido confirmado", suspended.Value.SuspensionReason);

    var doubleSuspend = suspended.Value.Suspend("Outro motivo", FixedNow.AddMinutes(15));
    Assert.True(doubleSuspend.IsFailure);
    Assert.Equal(AccountErrors.AccountAlreadySuspended.Code, doubleSuspend.Error.Code);

    var reactivated = suspended.Value.Reactivate();
    Assert.True(reactivated.IsSuccess);
    Assert.False(reactivated.Value.IsSuspended);
    Assert.Null(reactivated.Value.SuspendedAtUtc);
    Assert.Null(reactivated.Value.SuspensionReason);

    var doubleReactivate = reactivated.Value.Reactivate();
    Assert.True(doubleReactivate.IsFailure);
    Assert.Equal(AccountErrors.AccountNotSuspended.Code, doubleReactivate.Error.Code);

    var promoted = reactivated.Value.WithRole(AccountRole.Admin).RecordLogin(FixedNow.AddHours(1));
    Assert.Equal(AccountRole.Admin, promoted.Role);
    Assert.Equal(FixedNow.AddHours(1), promoted.LastLoginAtUtc);
  }

  /// <summary>
  /// Garante bloqueio com ErrorType.Forbidden no login com senha, login social e refresh quando a conta está suspensa.
  /// </summary>
  [Fact]
  public async Task Suspended_account_is_blocked_on_password_login_external_login_and_refresh()
  {
    var repo = new FakeAccountRepository();
    var hasher = new SimplePasswordHasher();
    var tokens = new JwtTokenIssuer(Options.Create(new AccountJwtOptions()));
    var clock = new FixedTimeProvider(FixedNow);

    var register = new RegisterAccount(repo, hasher, tokens, clock);
    var created = await register.ExecuteAsync("suspenso@liturg.test", "SenhaForte123", "Usuário", CancellationToken.None);
    Assert.True(created.IsSuccess);

    var createdUser = await repo.FindByEmailAsync("suspenso@liturg.test", CancellationToken.None);
    Assert.NotNull(createdUser);
    var userId = createdUser!.Id;
    await repo.LinkExternalAsync(userId, ExternalProvider.Google, "google-sub-1", CancellationToken.None);

    // Emite segundo refresh token para validar revogação global.
    var signIn = new SignInWithPassword(repo, hasher, tokens, clock);
    var secondSession = await signIn.ExecuteAsync("suspenso@liturg.test", "SenhaForte123", CancellationToken.None);
    Assert.True(secondSession.IsSuccess);

    // Verifica que LastLoginAtUtc foi registrado no login bem-sucedido.
    var activeUser = await repo.FindByIdAsync(userId, CancellationToken.None);
    Assert.NotNull(activeUser);
    Assert.Equal(FixedNow, activeUser!.LastLoginAtUtc);

    // Suspende a conta.
    var suspendedUser = activeUser.Suspend("Violação dos termos", FixedNow.AddMinutes(5)).Value;
    await repo.UpdateUserAsync(suspendedUser, CancellationToken.None);

    // 1. Login por senha deve falhar com Forbidden.
    var pwdLogin = await signIn.ExecuteAsync("suspenso@liturg.test", "SenhaForte123", CancellationToken.None);
    Assert.True(pwdLogin.IsFailure);
    Assert.Equal(ErrorType.Forbidden, pwdLogin.Error.ErrorType);
    Assert.Equal(AccountErrors.AccountSuspended.Code, pwdLogin.Error.Code);

    // 2. Login social deve falhar com Forbidden.
    var externalLogin = new SignInWithExternal(repo, new FakeExternalVerifier("google-sub-1", "suspenso@liturg.test"), tokens, clock);
    var extResult = await externalLogin.ExecuteAsync(ExternalProvider.Google, "fake-id-token", CancellationToken.None);
    Assert.True(extResult.IsFailure);
    Assert.Equal(ErrorType.Forbidden, extResult.Error.ErrorType);
    Assert.Equal(AccountErrors.AccountSuspended.Code, extResult.Error.Code);

    // 3. Refresh token deve falhar com Forbidden e revogar globalmente os refresh tokens restantes.
    var refresh = new RefreshSession(repo, tokens, clock);
    var refreshResult = await refresh.ExecuteAsync(created.Value.RefreshToken, CancellationToken.None);
    Assert.True(refreshResult.IsFailure);
    Assert.Equal(ErrorType.Forbidden, refreshResult.Error.ErrorType);
    Assert.Equal(AccountErrors.AccountSuspended.Code, refreshResult.Error.Code);

    // Segundo refresh token também foi revogado globalmente.
    var secondRefresh = await refresh.ExecuteAsync(secondSession.Value.RefreshToken, CancellationToken.None);
    Assert.True(secondRefresh.IsFailure);
    Assert.Equal(AccountErrors.InvalidRefresh.Code, secondRefresh.Error.Code);
  }

  /// <summary>
  /// Garante revogação global de múltiplos refresh tokens de um usuário preservando tokens de outros usuários.
  /// </summary>
  [Fact]
  public async Task RevokeAllRefreshTokensAsync_removes_only_target_user_tokens()
  {
    var repo = new FakeAccountRepository();
    var userA = await repo.CreateUserAsync("a@liturg.test", "A", "hash", CancellationToken.None);
    var userB = await repo.CreateUserAsync("b@liturg.test", "B", "hash", CancellationToken.None);

    await repo.StoreRefreshTokenAsync(userA.Id, "hash-a1", FixedNow.AddDays(30), CancellationToken.None);
    await repo.StoreRefreshTokenAsync(userA.Id, "hash-a2", FixedNow.AddDays(30), CancellationToken.None);
    await repo.StoreRefreshTokenAsync(userB.Id, "hash-b1", FixedNow.AddDays(30), CancellationToken.None);

    var revoked = await repo.RevokeAllRefreshTokensAsync(userA.Id, CancellationToken.None);
    Assert.Equal(2, revoked);
    Assert.Null(await repo.FindUserIdByRefreshHashAsync("hash-a1", FixedNow, CancellationToken.None));
    Assert.Null(await repo.FindUserIdByRefreshHashAsync("hash-a2", FixedNow, CancellationToken.None));
    Assert.Equal(userB.Id, await repo.FindUserIdByRefreshHashAsync("hash-b1", FixedNow, CancellationToken.None));
  }

  private sealed class SimplePasswordHasher : IPasswordHasher
  {
    public string Hash(string password) => $"h:{password}";

    public bool Verify(string password, string storedHash) => storedHash == $"h:{password}";
  }

  private sealed class FakeExternalVerifier(string subject, string email) : IExternalIdentityVerifier
  {
    public Task<Result<ExternalIdentityClaims>> VerifyAsync(
      ExternalProvider provider,
      string idToken,
      CancellationToken cancellationToken) =>
      Task.FromResult(Result.Success(new ExternalIdentityClaims(email, "Usuário", subject)));
  }

  private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
  {
    public override DateTimeOffset GetUtcNow() => now;
  }
}
