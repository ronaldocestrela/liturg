using Liturg.Modules.Account.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Renova access token com refresh rotativo.
/// </summary>
public sealed class RefreshSession(
  IAccountRepository repository,
  ITokenIssuer tokenIssuer,
  TimeProvider? timeProvider = null)
{
  private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
  /// <summary>
  /// Troca refresh válido por novo par.
  /// </summary>
  public async Task<Result<SessionResponse>> ExecuteAsync(
    string refreshToken,
    CancellationToken cancellationToken)
  {
    if (string.IsNullOrWhiteSpace(refreshToken))
    {
      return Result.Failure<SessionResponse>(AccountErrors.InvalidRefresh);
    }

    var nowUtc = _timeProvider.GetUtcNow();
    var hash = tokenIssuer.HashRefreshToken(refreshToken);
    var userId = await repository.FindUserIdByRefreshHashAsync(hash, nowUtc, cancellationToken);
    if (userId is null)
    {
      return Result.Failure<SessionResponse>(AccountErrors.InvalidRefresh);
    }

    await repository.RevokeRefreshTokenAsync(hash, cancellationToken);

    var user = await repository.FindByIdAsync(userId.Value, cancellationToken);
    if (user is null)
    {
      return Result.Failure<SessionResponse>(AccountErrors.InvalidRefresh);
    }

    if (user.IsSuspended)
    {
      await repository.RevokeAllRefreshTokensAsync(user.Id, cancellationToken);
      return Result.Failure<SessionResponse>(AccountErrors.AccountSuspended);
    }

    var pair = tokenIssuer.IssueTokenPair(user);
    var newHash = tokenIssuer.HashRefreshToken(pair.RefreshToken);
    await repository.StoreRefreshTokenAsync(
      user.Id,
      newHash,
      nowUtc.AddDays(30),
      cancellationToken);

    return Result.Success(SessionResponseMapping.From(user, pair));
  }
}