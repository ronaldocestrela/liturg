namespace Liturg.UI.Razor.Theme;

/// <summary>
/// Valores de cor da identidade para atributos testáveis e variáveis CSS inline.
/// </summary>
public static class ThemeTokens
{
  public const string PergaminhoBackground = "#FAF6EE";
  public const string PergaminhoText = "#1F1A17";
  public const string PergaminhoBorder = "#E6DEC9";

  public const string VigiliaBackground = "#14110F";
  public const string VigiliaText = "#F4ECE0";
  public const string VigiliaBorder = "#332B24";

  /// <summary>
  /// Monta variáveis CSS inline para Pergaminho ou Vigília; <c>null</c> em Sistema.
  /// </summary>
  /// <param name="appearance">Modo de aparência selecionado.</param>
  public static string? InlineStyleFor(LiturgAppearance appearance)
  {
    return appearance switch
    {
      LiturgAppearance.Pergaminho =>
        $"--liturg-bg: {PergaminhoBackground}; --liturg-text: {PergaminhoText}; --liturg-border: {PergaminhoBorder};",
      LiturgAppearance.Vigilia =>
        $"--liturg-bg: {VigiliaBackground}; --liturg-text: {VigiliaText}; --liturg-border: {VigiliaBorder};",
      _ => null
    };
  }
}