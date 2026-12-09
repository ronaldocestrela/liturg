using System.Text.Json;
using Liturg.Modules.Account.Application;
using Liturg.Modules.Backoffice.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Backoffice.Application;

/// <summary>
/// Caso de uso de login administrativo no Backoffice com emissão de JWT segregado e auditoria (ADR-0042).
/// </summary>
public sealed class SignInBackofficeOperator(
  IBackofficeIdentityService identityService,
  IBackofficeTokenIssuer tokenIssuer,
  IBackofficeRefreshTokenRepository refreshTokenRepository,
  IAdminAuditLogRepository auditLogRepository,
  TimeProvider? timeProvider = null)
{
  private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

  /// <summary>
  /// Autentica um operador administrativo e emite tokens exclusivos do Backoffice.
  /// </summary>
  /// <param name="email">E-mail do operador.</param>
  /// <param name="password">Senha informada.</param>
  /// <param name="ipAddress">IP de origem da requisição para auditoria.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com a sessão administrativa ou falha previsível.</returns>
  public async Task<Result<BackofficeSessionResponse>> ExecuteAsync(
    string email,
    string password,
    string? ipAddress,
    CancellationToken cancellationToken)
  {
    var nowUtc = _timeProvider.GetUtcNow();
    var verification = await identityService.VerifyAdminCredentialsAsync(email, password, cancellationToken);

    if (verification.IsFailure)
    {
      if (verification.Error.ErrorType == ErrorType.Forbidden)
      {
        var normalizedEmail = string.IsNullOrWhiteSpace(email) ? "desconhecido" : email.Trim().ToLowerInvariant();
        var deniedLog = AdminAuditLog.Create(
          nowUtc,
          Guid.Empty,
          normalizedEmail,
          "auth.login.denied",
          "BackofficeSession",
          normalizedEmail,
          $"Tentativa de acesso administrativo negada ({verification.Error.Code}).",
          JsonSerializer.Serialize(new { errorCode = verification.Error.Code }),
          ipAddress);

        if (deniedLog.IsSuccess)
        {
          await auditLogRepository.AddAsync(deniedLog.Value, cancellationToken);
        }
      }

      return Result.Failure<BackofficeSessionResponse>(verification.Error);
    }

    var op = verification.Value;
    var tokenPair = tokenIssuer.IssueTokenPair(op.UserId, op.Email, op.DisplayName, op.Role);
    var tokenHash = tokenIssuer.HashRefreshToken(tokenPair.RefreshToken);

    await refreshTokenRepository.StoreAsync(
      op.UserId,
      tokenHash,
      nowUtc.AddDays(tokenPair.RefreshLifetimeDays),
      cancellationToken);

    var auditEntry = AdminAuditLog.Create(
      nowUtc,
      op.UserId,
      op.Email,
      "auth.login.succeeded",
      "BackofficeSession",
      op.UserId.ToString(),
      "Autenticação administrativa concluída.",
      JsonSerializer.Serialize(new { role = op.Role }),
      ipAddress);

    if (auditEntry.IsSuccess)
    {
      await auditLogRepository.AddAsync(auditEntry.Value, cancellationToken);
    }

    return Result.Success(
      new BackofficeSessionResponse(
        tokenPair.AccessToken,
        tokenPair.RefreshToken,
        tokenPair.ExpiresInSeconds,
        new BackofficeOperatorProfile(op.UserId, op.Email, op.DisplayName, op.Role)));
  }
}
