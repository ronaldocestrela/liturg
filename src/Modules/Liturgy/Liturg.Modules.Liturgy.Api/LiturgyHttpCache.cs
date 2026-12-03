using Liturg.Modules.Liturgy.Domain;

namespace Liturg.Modules.Liturgy.Api;

/// <summary>
/// Define o valor de <c>Cache-Control</c> na resposta do GET de liturgia (ADR-0022).
/// </summary>
public static class LiturgyHttpCache
{
  private const string PublicLive = "public, max-age=300";
  private const string NoStore = "no-store";

  /// <summary>
  /// Escolhe o header de cache conforme atualização forçada e origem do conteúdo.
  /// </summary>
  /// <param name="forceRefresh">Quando <see langword="true"/>, o cliente pediu atualização na rede.</param>
  /// <param name="origin">Origem do agregado já resolvido pelo caso de uso.</param>
  /// <returns>Valor para <c>Cache-Control</c>.</returns>
  public static string ResolveCacheControl(bool forceRefresh, LiturgySource origin)
  {
    if (forceRefresh || origin == LiturgySource.CatalogoOffline)
    {
      return NoStore;
    }

    return PublicLive;
  }
}