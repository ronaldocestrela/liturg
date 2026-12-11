using Liturg.Modules.Account.Application;
using Liturg.Modules.Account.Domain;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Account;

/// <summary>
/// Testes unitários do contrato administrativo <see cref="AccountAdminService"/> (ADR-0041 e ADR-0044).
/// </summary>
public sealed class AccountAdminServiceTests
{
  [Fact]
  public async Task ListUsers_supports_search_status_role_and_pagination()
  {
    var repo = new FakeAccountRepository();
    var u1 = await repo.CreateUserAsync("alice@liturg.app", "Alice Maria", "hash", CancellationToken.None);
    var u2 = await repo.CreateUserAsync("bob@liturg.app", "Bob Suporte", "hash", CancellationToken.None);
    await repo.UpdateUserAsync(u2.WithRole(AccountRole.Support), CancellationToken.None);
    var u3 = await repo.CreateUserAsync("carlos@liturg.app", "Carlos Suspenso", "hash", CancellationToken.None);
    await repo.UpdateUserAsync(u3.Suspend("Abuso", DateTimeOffset.UtcNow).Value, CancellationToken.None);

    var service = new AccountAdminService(repo);

    var all = await service.ListUsersAsync(new AccountAdminListQuery(Page: 1, PageSize: 2), CancellationToken.None);
    Assert.True(all.IsSuccess);
    Assert.Equal(3, all.Value.TotalCount);
    Assert.Equal(2, all.Value.Items.Count);

    var onlySupport = await service.ListUsersAsync(new AccountAdminListQuery(Role: "Support"), CancellationToken.None);
    Assert.True(onlySupport.IsSuccess);
    Assert.Single(onlySupport.Value.Items);
    Assert.Equal(u2.Id, onlySupport.Value.Items[0].UserId);

    var onlySuspended = await service.ListUsersAsync(new AccountAdminListQuery(Status: "Suspended"), CancellationToken.None);
    Assert.True(onlySuspended.IsSuccess);
    Assert.Single(onlySuspended.Value.Items);
    Assert.Equal(u3.Id, onlySuspended.Value.Items[0].UserId);

    var search = await service.ListUsersAsync(new AccountAdminListQuery(Search: "alice"), CancellationToken.None);
    Assert.True(search.IsSuccess);
    Assert.Single(search.Value.Items);
    Assert.Equal(u1.Id, search.Value.Items[0].UserId);
  }

  [Fact]
  public async Task Suspend_revokes_client_refresh_tokens_and_Reactivate_restores_active()
  {
    var repo = new FakeAccountRepository();
    var user = await repo.CreateUserAsync("fiel@liturg.app", "Fiel", "hash", CancellationToken.None);
    await repo.StoreRefreshTokenAsync(user.Id, "tok1", DateTimeOffset.UtcNow.AddDays(1), CancellationToken.None);
    await repo.StoreRefreshTokenAsync(user.Id, "tok2", DateTimeOffset.UtcNow.AddDays(1), CancellationToken.None);

    var service = new AccountAdminService(repo);

    var suspended = await service.SuspendUserAsync(user.Id, "Violação de termos", CancellationToken.None);
    Assert.True(suspended.IsSuccess);
    Assert.Equal("Suspended", suspended.Value.Status);
    Assert.Equal(2, suspended.Value.RevokedClientRefreshTokens);

    var reactivated = await service.ReactivateUserAsync(user.Id, CancellationToken.None);
    Assert.True(reactivated.IsSuccess);
    Assert.Equal("Active", reactivated.Value.Status);
    Assert.Null(reactivated.Value.SuspendedAtUtc);
  }

  [Fact]
  public async Task ChangeUserRole_prevents_demoting_last_active_admin()
  {
    var repo = new FakeAccountRepository();
    var onlyAdmin = await repo.CreateUserAsync("admin@liturg.app", "Admin", "hash", CancellationToken.None);
    await repo.UpdateUserAsync(onlyAdmin.WithRole(AccountRole.Admin), CancellationToken.None);

    var service = new AccountAdminService(repo);

    var blocked = await service.ChangeUserRoleAsync(onlyAdmin.Id, "Support", CancellationToken.None);
    Assert.True(blocked.IsFailure);
    Assert.Equal(AccountErrors.CannotDemoteLastAdmin.Code, blocked.Error.Code);
    Assert.Equal(ErrorType.Conflict, blocked.Error.ErrorType);

    // Adicionando um segundo Admin, o rebaixamento passa a ser permitido.
    var secondAdmin = await repo.CreateUserAsync("admin2@liturg.app", "Admin 2", "hash", CancellationToken.None);
    await repo.UpdateUserAsync(secondAdmin.WithRole(AccountRole.Admin), CancellationToken.None);

    var allowed = await service.ChangeUserRoleAsync(onlyAdmin.Id, "Support", CancellationToken.None);
    Assert.True(allowed.IsSuccess);
    Assert.Equal("Admin", allowed.Value.PreviousRole);
    Assert.Equal("Support", allowed.Value.NewRole);
  }
}
