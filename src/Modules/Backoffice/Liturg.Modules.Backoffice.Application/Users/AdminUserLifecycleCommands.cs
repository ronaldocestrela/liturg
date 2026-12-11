using System.Text.Json;
using Liturg.Modules.Account.Application;
using Liturg.Modules.Backoffice.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Backoffice.Application.Users;

/// <summary>
/// Caso de uso auditado para suspender uma conta de usuário e revogar imediatamente todas as suas sessões (ADR-0042, ADR-0043 e ADR-0044).
/// </summary>
public sealed class SuspendAdminUserCommand(
  IAccountAdminService accountAdminService,
  IBackofficeRefreshTokenRepository backofficeRefreshTokens,
  AuditedAdminActionExecutor auditExecutor)
{
  /// <summary>
  /// Suspende a conta alvo, revoga seus refresh tokens no app e no Backoffice e grava auditoria obrigatória.
  /// </summary>
  public async Task<Result<AccountAdminLifecycleResult>> ExecuteAsync(
    Guid actorUserId,
    string actorEmail,
    Guid targetUserId,
    string? reason,
    string? ipAddress,
    CancellationToken cancellationToken)
  {
    if (actorUserId == targetUserId)
    {
      return Result.Failure<AccountAdminLifecycleResult>(BackofficeErrors.CannotModifyOwnAccount);
    }

    var auditContext = new AdminAuditContext(
      actorUserId,
      actorEmail,
      "user.suspend",
      "User",
      targetUserId.ToString(),
      reason ?? string.Empty,
      MetadataJson: null,
      IpAddress: ipAddress);

    return await auditExecutor.ExecuteAsync(
      auditContext,
      async ct =>
      {
        var result = await accountAdminService.SuspendUserAsync(targetUserId, reason ?? string.Empty, ct);
        if (result.IsFailure)
        {
          return result;
        }

        await backofficeRefreshTokens.RevokeAllForUserAsync(targetUserId, ct);
        return result;
      },
      cancellationToken);
  }
}

/// <summary>
/// Caso de uso auditado para reativar uma conta previamente suspensa (ADR-0042 e ADR-0044).
/// </summary>
public sealed class ReactivateAdminUserCommand(
  IAccountAdminService accountAdminService,
  AuditedAdminActionExecutor auditExecutor)
{
  /// <summary>
  /// Reativa a conta alvo e registra o motivo na trilha de auditoria.
  /// </summary>
  public Task<Result<AccountAdminLifecycleResult>> ExecuteAsync(
    Guid actorUserId,
    string actorEmail,
    Guid targetUserId,
    string? reason,
    string? ipAddress,
    CancellationToken cancellationToken)
  {
    var auditContext = new AdminAuditContext(
      actorUserId,
      actorEmail,
      "user.reactivate",
      "User",
      targetUserId.ToString(),
      reason ?? string.Empty,
      MetadataJson: null,
      IpAddress: ipAddress);

    return auditExecutor.ExecuteAsync(
      auditContext,
      ct => accountAdminService.ReactivateUserAsync(targetUserId, ct),
      cancellationToken);
  }
}

/// <summary>
/// Caso de uso auditado para forçar logout global de um usuário revogando todos os seus refresh tokens (ADR-0042 e ADR-0044).
/// </summary>
public sealed class RevokeAdminUserSessionsCommand(
  IAccountAdminService accountAdminService,
  IBackofficeRefreshTokenRepository backofficeRefreshTokens,
  AuditedAdminActionExecutor auditExecutor)
{
  /// <summary>
  /// Revoga todos os refresh tokens do app público e do Backoffice da conta alvo com auditoria obrigatória.
  /// </summary>
  public async Task<Result<AdminUserSessionsRevokedResult>> ExecuteAsync(
    Guid actorUserId,
    string actorEmail,
    Guid targetUserId,
    string? reason,
    string? ipAddress,
    CancellationToken cancellationToken)
  {
    var auditContext = new AdminAuditContext(
      actorUserId,
      actorEmail,
      "user.sessions.revoke",
      "User",
      targetUserId.ToString(),
      reason ?? string.Empty,
      MetadataJson: null,
      IpAddress: ipAddress);

    return await auditExecutor.ExecuteAsync(
      auditContext,
      async ct =>
      {
        var clientRevoked = await accountAdminService.RevokeUserSessionsAsync(targetUserId, ct);
        if (clientRevoked.IsFailure)
        {
          return Result.Failure<AdminUserSessionsRevokedResult>(clientRevoked.Error);
        }

        var backofficeRevoked = await backofficeRefreshTokens.RevokeAllForUserAsync(targetUserId, ct);
        return Result.Success(new AdminUserSessionsRevokedResult(
          targetUserId,
          clientRevoked.Value,
          backofficeRevoked));
      },
      cancellationToken);
  }
}

/// <summary>
/// Caso de uso auditado para alterar o papel operacional de uma conta (restrito a <c>Admin</c>, ADR-0042 e ADR-0044).
/// </summary>
public sealed class ChangeAdminUserRoleCommand(
  IAccountAdminService accountAdminService,
  IBackofficeRefreshTokenRepository backofficeRefreshTokens,
  AuditedAdminActionExecutor auditExecutor)
{
  /// <summary>
  /// Altera o papel da conta alvo, revogando refresh tokens administrativos se rebaixada para <c>User</c>.
  /// </summary>
  public async Task<Result<AccountAdminRoleChangeResult>> ExecuteAsync(
    Guid actorUserId,
    string actorEmail,
    Guid targetUserId,
    string? newRole,
    string? reason,
    string? ipAddress,
    CancellationToken cancellationToken)
  {
    if (actorUserId == targetUserId)
    {
      return Result.Failure<AccountAdminRoleChangeResult>(BackofficeErrors.CannotModifyOwnAccount);
    }

    var metadata = JsonSerializer.Serialize(new { requestedRole = newRole?.Trim() });
    var auditContext = new AdminAuditContext(
      actorUserId,
      actorEmail,
      "user.role.change",
      "User",
      targetUserId.ToString(),
      reason ?? string.Empty,
      MetadataJson: metadata,
      IpAddress: ipAddress);

    return await auditExecutor.ExecuteAsync(
      auditContext,
      async ct =>
      {
        var result = await accountAdminService.ChangeUserRoleAsync(targetUserId, newRole ?? string.Empty, ct);
        if (result.IsFailure)
        {
          return result;
        }

        if (string.Equals(result.Value.NewRole, "User", StringComparison.OrdinalIgnoreCase))
        {
          await backofficeRefreshTokens.RevokeAllForUserAsync(targetUserId, ct);
        }

        return result;
      },
      cancellationToken);
  }
}
