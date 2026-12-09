using Liturg.Modules.Account.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Implementação do contrato administrativo de contas exposto pelo módulo Account ao Backoffice (ADR-0041 e ADR-0044).
/// </summary>
public sealed class AccountAdminService(
  IAccountRepository repository,
  TimeProvider? timeProvider = null) : IAccountAdminService
{
  private const int MaxPageSize = 100;
  private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

  private static readonly Error InvalidStatusFilter =
    new("account.invalid_status_filter", "Status de conta inválido. Utilize Active ou Suspended.", ErrorType.Validation);

  private static readonly Error InvalidDateRange =
    new("account.invalid_date_range", "A data inicial do filtro não pode ser maior que a data final.", ErrorType.Validation);

  private static readonly Error InvalidPagination =
    new("account.invalid_pagination", "Os parâmetros de paginação devem informar page >= 1 e pageSize entre 1 e 100.", ErrorType.Validation);

  /// <inheritdoc />
  public async Task<Result<AccountAdminUserPage>> ListUsersAsync(
    AccountAdminListQuery query,
    CancellationToken cancellationToken)
  {
    ArgumentNullException.ThrowIfNull(query);

    if (query.Page < 1 || query.PageSize < 1 || query.PageSize > MaxPageSize)
    {
      return Result.Failure<AccountAdminUserPage>(InvalidPagination);
    }

    if (query.CreatedFromUtc.HasValue
        && query.CreatedToUtc.HasValue
        && query.CreatedFromUtc.Value > query.CreatedToUtc.Value)
    {
      return Result.Failure<AccountAdminUserPage>(InvalidDateRange);
    }

    AccountStatus? parsedStatus = null;
    if (!string.IsNullOrWhiteSpace(query.Status))
    {
      if (!Enum.TryParse<AccountStatus>(query.Status.Trim(), ignoreCase: true, out var statusValue)
          || !Enum.IsDefined(statusValue))
      {
        return Result.Failure<AccountAdminUserPage>(InvalidStatusFilter);
      }

      parsedStatus = statusValue;
    }

    AccountRole? parsedRole = null;
    if (!string.IsNullOrWhiteSpace(query.Role))
    {
      if (!Enum.TryParse<AccountRole>(query.Role.Trim(), ignoreCase: true, out var roleValue)
          || !Enum.IsDefined(roleValue))
      {
        return Result.Failure<AccountAdminUserPage>(AccountErrors.InvalidRole);
      }

      parsedRole = roleValue;
    }

    var filter = new AccountUserSearchFilter(
      string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
      parsedStatus,
      parsedRole,
      query.CreatedFromUtc?.ToUniversalTime(),
      query.CreatedToUtc?.ToUniversalTime(),
      query.IncludeUserIds,
      query.ExcludeUserIds,
      query.Page,
      query.PageSize);

    var page = await repository.QueryUsersAsync(filter, cancellationToken);
    var items = page.Items
      .Select(u => new AccountAdminUserListItem(
        u.Id,
        u.Email,
        u.DisplayName,
        u.Status.ToString(),
        u.Role.ToString(),
        u.CreatedAtUtc,
        u.LastLoginAtUtc,
        u.SuspendedAtUtc,
        u.SuspensionReason))
      .ToList();

    return Result.Success(new AccountAdminUserPage(items, query.Page, query.PageSize, page.TotalCount));
  }

  /// <inheritdoc />
  public async Task<Result<AccountAdminUserDetail>> GetUserDetailAsync(
    Guid userId,
    CancellationToken cancellationToken)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<AccountAdminUserDetail>(AccountErrors.AccountNotFound);
    }

    var summary = await repository.GetOperationalSummaryAsync(userId, _timeProvider.GetUtcNow(), cancellationToken);
    if (summary is null)
    {
      return Result.Failure<AccountAdminUserDetail>(AccountErrors.AccountNotFound);
    }

    var user = summary.User;
    return Result.Success(new AccountAdminUserDetail(
      user.Id,
      user.Email,
      user.DisplayName,
      !string.IsNullOrEmpty(user.PasswordHash),
      user.Status.ToString(),
      user.Role.ToString(),
      user.CreatedAtUtc,
      user.LastLoginAtUtc,
      user.SuspendedAtUtc,
      user.SuspensionReason,
      summary.LinkedProviders.Select(p => p.ToString()).OrderBy(p => p, StringComparer.Ordinal).ToList(),
      summary.ActiveRefreshTokenCount,
      summary.FavoritesCount,
      summary.RosaryCompletionsCount,
      summary.DevotionalActivitiesCount));
  }

  /// <inheritdoc />
  public async Task<Result<AccountAdminLifecycleResult>> SuspendUserAsync(
    Guid userId,
    string reason,
    CancellationToken cancellationToken)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<AccountAdminLifecycleResult>(AccountErrors.AccountNotFound);
    }

    var user = await repository.FindByIdAsync(userId, cancellationToken);
    if (user is null)
    {
      return Result.Failure<AccountAdminLifecycleResult>(AccountErrors.AccountNotFound);
    }

    var suspendResult = user.Suspend(reason, _timeProvider.GetUtcNow());
    if (suspendResult.IsFailure)
    {
      return Result.Failure<AccountAdminLifecycleResult>(suspendResult.Error);
    }

    await repository.UpdateUserAsync(suspendResult.Value, cancellationToken);
    var revokedTokens = await repository.RevokeAllRefreshTokensAsync(userId, cancellationToken);

    var updated = suspendResult.Value;
    return Result.Success(new AccountAdminLifecycleResult(
      updated.Id,
      updated.Email,
      updated.Status.ToString(),
      updated.SuspendedAtUtc,
      updated.SuspensionReason,
      revokedTokens));
  }

  /// <inheritdoc />
  public async Task<Result<AccountAdminLifecycleResult>> ReactivateUserAsync(
    Guid userId,
    CancellationToken cancellationToken)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<AccountAdminLifecycleResult>(AccountErrors.AccountNotFound);
    }

    var user = await repository.FindByIdAsync(userId, cancellationToken);
    if (user is null)
    {
      return Result.Failure<AccountAdminLifecycleResult>(AccountErrors.AccountNotFound);
    }

    var reactivateResult = user.Reactivate();
    if (reactivateResult.IsFailure)
    {
      return Result.Failure<AccountAdminLifecycleResult>(reactivateResult.Error);
    }

    await repository.UpdateUserAsync(reactivateResult.Value, cancellationToken);

    var updated = reactivateResult.Value;
    return Result.Success(new AccountAdminLifecycleResult(
      updated.Id,
      updated.Email,
      updated.Status.ToString(),
      updated.SuspendedAtUtc,
      updated.SuspensionReason,
      0));
  }

  /// <inheritdoc />
  public async Task<Result<int>> RevokeUserSessionsAsync(
    Guid userId,
    CancellationToken cancellationToken)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<int>(AccountErrors.AccountNotFound);
    }

    var user = await repository.FindByIdAsync(userId, cancellationToken);
    if (user is null)
    {
      return Result.Failure<int>(AccountErrors.AccountNotFound);
    }

    var revokedCount = await repository.RevokeAllRefreshTokensAsync(userId, cancellationToken);
    return Result.Success(revokedCount);
  }

  /// <inheritdoc />
  public async Task<Result<AccountAdminRoleChangeResult>> ChangeUserRoleAsync(
    Guid userId,
    string newRole,
    CancellationToken cancellationToken)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<AccountAdminRoleChangeResult>(AccountErrors.AccountNotFound);
    }

    if (string.IsNullOrWhiteSpace(newRole)
        || !Enum.TryParse<AccountRole>(newRole.Trim(), ignoreCase: true, out var parsedRole)
        || !Enum.IsDefined(parsedRole))
    {
      return Result.Failure<AccountAdminRoleChangeResult>(AccountErrors.InvalidRole);
    }

    var user = await repository.FindByIdAsync(userId, cancellationToken);
    if (user is null)
    {
      return Result.Failure<AccountAdminRoleChangeResult>(AccountErrors.AccountNotFound);
    }

    // Impede deixar a plataforma sem nenhum administrador ativo.
    if (user.Role == AccountRole.Admin && parsedRole != AccountRole.Admin && !user.IsSuspended)
    {
      var activeAdmins = await repository.CountActiveAdminsAsync(cancellationToken);
      if (activeAdmins <= 1)
      {
        return Result.Failure<AccountAdminRoleChangeResult>(AccountErrors.CannotDemoteLastAdmin);
      }
    }

    var previousRole = user.Role.ToString();
    if (user.Role != parsedRole)
    {
      var updated = user.WithRole(parsedRole);
      await repository.UpdateUserAsync(updated, cancellationToken);
    }

    return Result.Success(new AccountAdminRoleChangeResult(
      user.Id,
      user.Email,
      previousRole,
      parsedRole.ToString()));
  }
}
