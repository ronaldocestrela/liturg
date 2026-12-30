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
  /// URL pública principal do aplicativo.
  /// </summary>
  public const string AppUrl = "https://liturg.app";

  /// <summary>
  /// Rodapé de compartilhamento da Liturgia Diária (ADR-0001).
  /// </summary>
  public const string LiturgyShareFooter = $"— Acompanhe a Liturgia Diária no {Name}\n{AppUrl}";

  /// <summary>
  /// Rodapé de compartilhamento de orações.
  /// </summary>
  public const string PrayerShareFooter = $"— Reze e encontre outras orações no {Name}\n{AppUrl}";

  /// <summary>
  /// Rodapé de compartilhamento dos terços guiados.
  /// </summary>
  public const string RosaryShareFooter = $"— Reze o Terço guiado no {Name}\n{AppUrl}";

  /// <summary>
  /// Encerramento padrão de textos compartilhados (ADR-0001).
  /// </summary>
  public const string ShareSignature = LiturgyShareFooter;
}