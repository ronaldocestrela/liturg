using Liturg.Modules.Backoffice.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Backoffice.Application;

/// <summary>
/// Caso de uso de encerramento de sessão administrativa com revogação de refresh token e auditoria (ADR-0042).
/// </summary>
public sealed class SignOutBackofficeOperator(
  IBackofficeTokenIssuer tokenIssuer,
  IBackofficeRefreshTokenRepository refreshTokenRepository,
  IAdminAuditLogRepository auditLogRepository,
  TimeProvider? timeProvider = null)
{
  private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

  /// <summary>
  /// Revoga o refresh token informado e registra o encerramento da sessão na trilha de auditoria.
  /// </summary>
  /// <param name="actorUserId">Identificador do operador autenticado.</param>
  /// <param name="actorEmail">E-mail do operador autenticado.</param>
  /// <param name="refreshToken">Refresh token a revogar.</param>
  /// <param name="ipAddress">IP de origem da requisição.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result"/> indicando conclusão da operação.</returns>
  public async Task<Result> ExecuteAsync(
    Guid actorUserId,
    string actorEmail,
    string? refreshToken,
    string? ipAddress,
    CancellationToken cancellationToken)
  {
    if (!string.IsNullOrWhiteSpace(refreshToken))
    {
      var hash = tokenIssuer.HashRefreshToken(refreshToken);
      await refreshTokenRepository.RevokeByHashAsync(hash, cancellationToken);
    }

    var auditEntry = AdminAuditLog.Create(
      _timeProvider.GetUtcNow(),
      actorUserId,
      string.IsNullOrWhiteSpace(actorEmail) ? "desconhecido" : actorEmail,
      "auth.logout",
      "BackofficeSession",
      actorUserId.ToString(),
      "Encerramento explícito de sessão administrativa.",
      null,
      ipAddress);

    if (auditEntry.IsSuccess)
    {
      await auditLogRepository.AddAsync(auditEntry.Value, cancellationToken);
    }

    return Result.Success();
  }
}
