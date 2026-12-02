using Liturg.UI.Razor.Theme;

namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Preferências de tema, escala e háptica no dispositivo.
/// </summary>
public interface IUserPreferencesStore
{
  /// <summary>
  /// Escala de leitura ativa.
  /// </summary>
  decimal ReadingScale { get; }

  /// <summary>
  /// Aparência ativa.
  /// </summary>
  LiturgAppearance Appearance { get; }

  /// <summary>
  /// Háptica ligada (ignorado em hosts sem suporte).
  /// </summary>
  bool HapticsEnabled { get; }

  /// <summary>
  /// Carrega preferências salvas.
  /// </summary>
  Task LoadAsync();

  /// <summary>
  /// Persiste escala, aparência e háptica.
  /// </summary>
  Task SaveAsync(decimal scale, LiturgAppearance appearance, bool hapticsEnabled);
}