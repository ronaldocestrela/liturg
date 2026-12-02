using Liturg.Modules.Account.Domain;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Lê favoritos sincronizados.
/// </summary>
public sealed class GetFavorites(IAccountRepository repository)
{
  /// <summary>
  /// Obtém documento atual.
  /// </summary>
  public Task<FavoriteSnapshot> ExecuteAsync(Guid userId, CancellationToken cancellationToken) =>
    repository.GetFavoritesAsync(userId, cancellationToken);
}