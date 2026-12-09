using Liturg.Modules.Account.Application;
using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.SharedKernel;

namespace Liturg.Modules.Backoffice.Application.Users;

/// <summary>
/// Parâmetros de consulta para listagem paginada e filtrada de usuários no Backoffice.
/// </summary>
/// <param name="Search">Termo opcional para busca em e-mail ou nome de exibição.</param>
/// <param name="Status">Filtro opcional por status da conta (<c>Active</c> ou <c>Suspended</c>).</param>
/// <param name="Role">Filtro opcional por papel (<c>User</c>, <c>Analyst</c>, <c>Support</c> ou <c>Admin</c>).</param>
/// <param name="SubscriptionStatus">Filtro opcional por status de assinatura (<c>Active</c>, <c>GracePeriod</c>, <c>Canceled</c>, <c>Expired</c>, <c>Revoked</c>, <c>None</c>).</param>
/// <param name="Provider">Filtro opcional por provedor de assinatura (<c>stripe</c>, <c>google-play</c>, <c>apple-app-store</c>, <c>manual</c>).</param>
/// <param name="CreatedFromUtc">Data/hora UTC inicial de cadastro.</param>
/// <param name="CreatedToUtc">Data/hora UTC final de cadastro.</param>
/// <param name="Page">Número da página (base 1).</param>
/// <param name="PageSize">Itens por página (1 a 100).</param>
public sealed record ListAdminUsersFilter(
  string? Search = null,
  string? Status = null,
  string? Role = null,
  string? SubscriptionStatus = null,
  string? Provider = null,
  DateTimeOffset? CreatedFromUtc = null,
  DateTimeOffset? CreatedToUtc = null,
  int Page = 1,
  int PageSize = 20);

/// <summary>
/// Caso de uso de listagem paginada e filtrada de usuários no Backoffice sem acoplamento de DbContext entre módulos (ADR-0041 e ADR-0044).
/// </summary>
public sealed class ListAdminUsersQuery(
  IAccountAdminService accountAdminService,
  ISubscriptionAdminService subscriptionAdminService)
{
  /// <summary>
  /// Executa a busca paginada combinando filtros de conta e assinatura via contratos de Application.
  /// </summary>
  public async Task<Result<AdminUserListPage>> ExecuteAsync(
    ListAdminUsersFilter filter,
    CancellationToken cancellationToken)
  {
    ArgumentNullException.ThrowIfNull(filter);

    IReadOnlyCollection<Guid>? includeUserIds = null;
    IReadOnlyCollection<Guid>? excludeUserIds = null;

    var hasSubscriptionFilter = !string.IsNullOrWhiteSpace(filter.SubscriptionStatus)
      || !string.IsNullOrWhiteSpace(filter.Provider);

    if (hasSubscriptionFilter)
    {
      var matchResult = await subscriptionAdminService.FindUserIdsByFilterAsync(
        filter.SubscriptionStatus,
        filter.Provider,
        cancellationToken);

      if (matchResult.IsFailure)
      {
        return Result.Failure<AdminUserListPage>(matchResult.Error);
      }

      if (matchResult.Value.IsExcludeFilter)
      {
        excludeUserIds = matchResult.Value.UserIds;
      }
      else
      {
        includeUserIds = matchResult.Value.UserIds;
      }
    }

    var accountQuery = new AccountAdminListQuery(
      Search: filter.Search,
      Status: filter.Status,
      Role: filter.Role,
      CreatedFromUtc: filter.CreatedFromUtc,
      CreatedToUtc: filter.CreatedToUtc,
      IncludeUserIds: includeUserIds,
      ExcludeUserIds: excludeUserIds,
      Page: filter.Page,
      PageSize: filter.PageSize);

    var accountPageResult = await accountAdminService.ListUsersAsync(accountQuery, cancellationToken);
    if (accountPageResult.IsFailure)
    {
      return Result.Failure<AdminUserListPage>(accountPageResult.Error);
    }

    var page = accountPageResult.Value;
    var userIds = page.Items.Select(u => u.UserId).ToList();

    IReadOnlyDictionary<Guid, SubscriptionAdminSummary> subscriptionsByUser =
      new Dictionary<Guid, SubscriptionAdminSummary>();

    if (userIds.Count > 0)
    {
      var subMapResult = await subscriptionAdminService.GetLatestByUserIdsAsync(userIds, cancellationToken);
      if (subMapResult.IsFailure)
      {
        return Result.Failure<AdminUserListPage>(subMapResult.Error);
      }

      subscriptionsByUser = subMapResult.Value;
    }

    var items = page.Items
      .Select(u => new AdminUserSummaryItem(
        u.UserId,
        u.Email,
        u.DisplayName,
        u.Status,
        u.Role,
        u.CreatedAtUtc,
        u.LastLoginAtUtc,
        u.SuspendedAtUtc,
        u.SuspensionReason,
        subscriptionsByUser.TryGetValue(u.UserId, out var sub) ? sub : null))
      .ToList();

    return Result.Success(new AdminUserListPage(items, page.Page, page.PageSize, page.TotalCount));
  }
}
