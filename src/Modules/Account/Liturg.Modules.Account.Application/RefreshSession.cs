using Liturg.Modules.Account.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Renova access token com refresh rotativo.
/// </summary>
public sealed class RefreshSession(
  IAccountRepository repository,
  ITokenIssuer tokenIssuer)
{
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

    var hash = tokenIssuer.HashRefreshToken(refreshToken);
    var userId = await repository.FindUserIdByRefreshHashAsync(hash, DateTimeOffset.UtcNow, cancellationToken);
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

    var pair = tokenIssuer.IssueTokenPair(user);
    var newHash = tokenIssuer.HashRefreshToken(pair.RefreshToken);
    await repository.StoreRefreshTokenAsync(
      user.Id,
      newHash,
      DateTimeOffset.UtcNow.AddDays(30),
      cancellationToken);

    return Result.Success(SessionResponseMapping.From(user, pair));
  }
}