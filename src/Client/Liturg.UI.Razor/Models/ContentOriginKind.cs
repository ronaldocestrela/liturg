namespace Liturg.UI.Razor.Models;

/// <summary>
/// Origem do conteúdo exibido na liturgia (ao vivo ou catálogo local).
/// </summary>
public enum ContentOriginKind
{
  /// <summary>
  /// Fonte CNBB atualizada pela API.
  /// </summary>
  AoVivo,

  /// <summary>
  /// Catálogo embutido em modo offline.
  /// </summary>
  CatalogoOffline
}