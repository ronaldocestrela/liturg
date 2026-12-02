namespace Liturg.Client.Shared.Services;

/// <summary>
/// Controla a folha de ajustes compartilhada pelo layout.
/// </summary>
public sealed class SettingsPanelService
{
  /// <summary>
  /// Indica se o painel está visível.
  /// </summary>
  public bool IsOpen { get; private set; }

  /// <summary>
  /// Notifica alteração de visibilidade.
  /// </summary>
  public event Action? Changed;

  /// <summary>
  /// Abre ajustes.
  /// </summary>
  public void Open()
  {
    IsOpen = true;
    Changed?.Invoke();
  }

  /// <summary>
  /// Fecha ajustes.
  /// </summary>
  public void Close()
  {
    IsOpen = false;
    Changed?.Invoke();
  }
}