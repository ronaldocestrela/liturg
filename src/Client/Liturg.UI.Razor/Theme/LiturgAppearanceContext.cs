using Microsoft.AspNetCore.Components;

namespace Liturg.UI.Razor.Theme;

/// <summary>
/// Preferência de aparência exposta à árvore de componentes via cascata.
/// </summary>
public sealed class LiturgAppearanceContext
{
  /// <summary>
  /// Aparência atualmente salva.
  /// </summary>
  public required LiturgAppearance Appearance { get; init; }

  /// <summary>
  /// Persiste uma nova aparência (tema, armazenamento e sincronização).
  /// </summary>
  public required EventCallback<LiturgAppearance> OnAppearanceSelected { get; init; }

  /// <summary>
  /// Indica se o host forneceu o callback de persistência.
  /// </summary>
  public bool IsAvailable => OnAppearanceSelected.HasDelegate;
}