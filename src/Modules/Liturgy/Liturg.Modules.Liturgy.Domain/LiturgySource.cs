namespace Liturg.Modules.Liturgy.Domain;

/// <summary>
/// Indica se o conteúdo veio da API CNBB ou do catálogo embutido.
/// </summary>
public enum LiturgySource
{
  /// <summary>
  /// Fonte ao vivo (API pública Liturgia Diária).
  /// </summary>
  AoVivo,

  /// <summary>
  /// Catálogo local embutido (modo offline).
  /// </summary>
  CatalogoOffline
}