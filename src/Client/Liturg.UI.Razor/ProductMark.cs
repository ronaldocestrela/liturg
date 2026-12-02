namespace Liturg.UI.Razor;

/// <summary>
/// Marca pública do produto na interface (ADR-0001).
/// </summary>
public static class ProductMark
{
  /// <summary>
  /// Nome exibido ao usuário e em atributos alternativos de imagem.
  /// </summary>
  public const string Name = "LITURG";

  /// <summary>
  /// Encerramento de textos compartilhados (ADR-0001).
  /// </summary>
  public const string ShareSignature = "— Compartilhado via LITURG";
}