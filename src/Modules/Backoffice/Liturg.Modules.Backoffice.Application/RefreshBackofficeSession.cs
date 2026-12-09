using Liturg.Modules.Account.Application;
using Liturg.Modules.Backoffice.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Backoffice.Application;

/// <summary>
/// Caso de uso de renovação rotativa de sessão administrativa no Backoffice (ADR-0042).
/// </summary>
public sealed class RefreshBackofficeSession(
  IBackofficeIdentityService identityService,
  IBackofficeTokenIssuer tokenIssuer,
  IBackofficeRefreshTokenRepository refreshTokenRepository,
  TimeProvider? timeProvider = null)
{
  private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

  /// <summary>
  /// Troca um refresh token administrativo válido por um novo par de tokens, revalidando status e papel do operador.
  /// </summary>
  /// <param name="refreshToken">Refresh token opaco do Backoffice.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com nova sessão administrativa ou erro de sessão inválida/proibida.</returns>
  public async Task<Result<BackofficeSessionResponse>> ExecuteAsync(
    string refreshToken,
    CancellationToken cancellationToken)
  {
    if (string.IsNullOrWhiteSpace(refreshToken))
    {
      return Result.Failure<BackofficeSessionResponse>(BackofficeErrors.InvalidRefreshToken);
    }

    var nowUtc = _timeProvider.GetUtcNow();
    var hash = tokenIssuer.HashRefreshToken(refreshToken);
    var userId = await refreshTokenRepository.FindUserIdByValidHashAsync(hash, nowUtc, cancellationToken);
    if (userId is null)
    {
      return Result.Failure<BackofficeSessionResponse>(BackofficeErrors.InvalidRefreshToken);
    }

    await refreshTokenRepository.RevokeByHashAsync(hash, cancellationToken);

    var operatorResult = await identityService.FindOperatorByIdAsync(userId.Value, cancellationToken);
    if (operatorResult.IsFailure)
    {
      await refreshTokenRepository.RevokeAllForUserAsync(userId.Value, cancellationToken);
      return Result.Failure<BackofficeSessionResponse>(BackofficeErrors.InvalidRefreshToken);
    }

    var op = operatorResult.Value;
    if (op.IsSuspended)
    {
      await refreshTokenRepository.RevokeAllForUserAsync(op.UserId, cancellationToken);
      return Result.Failure<BackofficeSessionResponse>(BackofficeErrors.OperatorSuspended);
    }

    if (!op.IsAdministrativeRole)
    {
      await refreshTokenRepository.RevokeAllForUserAsync(op.UserId, cancellationToken);
      return Result.Failure<BackofficeSessionResponse>(BackofficeErrors.InsufficientRole);
    }

    var tokenPair = tokenIssuer.IssueTokenPair(op.UserId, op.Email, op.DisplayName, op.Role);
    var newHash = tokenIssuer.HashRefreshToken(tokenPair.RefreshToken);
    await refreshTokenRepository.StoreAsync(
      op.UserId,
      newHash,
      nowUtc.AddDays(tokenPair.RefreshLifetimeDays),
      cancellationToken);

    return Result.Success(
      new BackofficeSessionResponse(
        tokenPair.AccessToken,
        tokenPair.RefreshToken,
        tokenPair.ExpiresInSeconds,
        new BackofficeOperatorProfile(op.UserId, op.Email, op.DisplayName, op.Role)));
  }
}
