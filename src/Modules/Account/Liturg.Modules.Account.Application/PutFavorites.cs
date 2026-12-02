using Liturg.Modules.Account.Domain;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Grava favoritos com controle de versão.
/// </summary>
public sealed class PutFavorites(IAccountRepository repository)
{
  /// <summary>
  /// Aplica escrita se a versão coincidir.
  /// </summary>
  public async Task<SyncWriteResult<FavoriteSnapshot>> ExecuteAsync(
    Guid userId,
    long clientVersion,
    IReadOnlyList<string> prayerIds,
    CancellationToken cancellationToken)
  {
    var server = await repository.GetFavoritesAsync(userId, cancellationToken);
    var clientSnapshot = new FavoriteSnapshot(clientVersion, prayerIds.Distinct(StringComparer.Ordinal).ToList());

    var validation = VersionedSync.ValidateWrite(server.Version, clientVersion);
    if (validation.IsFailure)
    {
      if (validation.Error.Code == AccountErrors.SyncConflict.Code)
      {
        return SyncWriteResult<FavoriteSnapshot>.Conflict(server, clientSnapshot);
      }

      return SyncWriteResult<FavoriteSnapshot>.Failure(validation.Error);
    }

    var saved = await repository.SaveFavoritesAsync(
      userId,
      VersionedSync.NextVersion(server.Version),
      clientSnapshot.PrayerIds,
      cancellationToken);

    return SyncWriteResult<FavoriteSnapshot>.Success(saved);
  }
}