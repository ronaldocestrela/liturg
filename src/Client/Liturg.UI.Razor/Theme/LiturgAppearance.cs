namespace Liturg.UI.Razor.Theme;

/// <summary>
/// Modo de aparência da interface: segue o sistema ou fixa Pergaminho ou Vigília.
/// </summary>
public enum LiturgAppearance
{
  /// <summary>
  /// Segue <c>prefers-color-scheme</c> do navegador.
  /// </summary>
  Sistema,

  /// <summary>
  /// Tema claro pergaminho.
  /// </summary>
  Pergaminho,

  /// <summary>
  /// Tema escuro vigília.
  /// </summary>
  Vigilia
}