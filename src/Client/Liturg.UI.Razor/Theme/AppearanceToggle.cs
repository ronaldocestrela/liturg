namespace Liturg.UI.Razor.Theme;

/// <summary>
/// Regras para alternar Pergaminho e Vigília a partir da aparência salva.
/// </summary>
public static class AppearanceToggle
{
  /// <summary>
  /// Indica se a interface está efetivamente no modo escuro.
  /// </summary>
  /// <param name="appearance">Preferência salva.</param>
  /// <param name="systemPrefersDark">Resultado de <c>prefers-color-scheme: dark</c> quando em Sistema.</param>
  public static bool IsEffectivelyDark(LiturgAppearance appearance, bool systemPrefersDark) =>
    appearance switch
    {
      LiturgAppearance.Vigilia => true,
      LiturgAppearance.Pergaminho => false,
      _ => systemPrefersDark
    };

  /// <summary>
  /// Aparência gravada após o toque no botão de alternância.
  /// </summary>
  /// <param name="appearance">Preferência atual.</param>
  /// <param name="systemPrefersDark">Esquema do sistema quando a preferência é Sistema.</param>
  public static LiturgAppearance Next(LiturgAppearance appearance, bool systemPrefersDark) =>
    appearance switch
    {
      LiturgAppearance.Pergaminho => LiturgAppearance.Vigilia,
      LiturgAppearance.Vigilia => LiturgAppearance.Pergaminho,
      _ => systemPrefersDark ? LiturgAppearance.Pergaminho : LiturgAppearance.Vigilia
    };

  /// <summary>
  /// Rótulo acessível do botão conforme o destino do próximo toque.
  /// </summary>
  public static string AriaLabel(LiturgAppearance appearance, bool systemPrefersDark)
  {
    var effectivelyDark = IsEffectivelyDark(appearance, systemPrefersDark);
    return effectivelyDark ? "Ativar modo claro" : "Ativar modo escuro";
  }
}