using Microsoft.JSInterop;

namespace Liturg.Backoffice.Services;

/// <summary>
/// Modos de tema oficiais do LITURG aplicados ao Backoffice (<c>agents.md</c> §5).
/// </summary>
public enum BackofficeThemeMode
{
  /// <summary>Segue automaticamente a preferência do sistema operacional.</summary>
  System,

  /// <summary>Tema claro Pergaminho (<c>#FAF6EE</c>).</summary>
  Pergaminho,

  /// <summary>Tema escuro Vigília (<c>#14110F</c>).</summary>
  Vigilia
}

/// <summary>
/// Estado escopado da preferência visual (Pergaminho / Vigília / Sistema) do Backoffice.
/// </summary>
public sealed class BackofficeThemeState
{
  private const string StorageKey = "liturg.backoffice.theme";
  private readonly IJSRuntime _js;

  /// <summary>Modo de tema atualmente ativo.</summary>
  public BackofficeThemeMode Mode { get; private set; } = BackofficeThemeMode.System;

  /// <summary>Classe CSS correspondente ao modo atual.</summary>
  public string CssClass => Mode switch
  {
    BackofficeThemeMode.Pergaminho => "bo-theme-pergaminho",
    BackofficeThemeMode.Vigilia => "bo-theme-vigilia",
    _ => "bo-theme-sistema"
  };

  /// <summary>Evento disparado sempre que o modo de tema muda.</summary>
  public event Action? Changed;

  /// <summary>
  /// Inicializa o controlador de tema com interoperabilidade JavaScript.
  /// </summary>
  public BackofficeThemeState(IJSRuntime js)
  {
    ArgumentNullException.ThrowIfNull(js);
    _js = js;
  }

  /// <summary>
  /// Carrega a preferência de tema salva em <c>localStorage</c>.
  /// </summary>
  public async Task InitializeAsync(CancellationToken ct = default)
  {
    try
    {
      var saved = await _js.InvokeAsync<string?>("liturgBackoffice.getLocalItem", ct, StorageKey);
      if (Enum.TryParse<BackofficeThemeMode>(saved, ignoreCase: true, out var parsed))
      {
        Mode = parsed;
        Changed?.Invoke();
      }
    }
    catch (Exception ex) when (ex is InvalidOperationException or JSException or TaskCanceledException)
    {
      // Ignora durante prerendering.
    }
  }

  /// <summary>
  /// Altera o tema ativo e persiste a escolha em <c>localStorage</c>.
  /// </summary>
  public async Task SetModeAsync(BackofficeThemeMode mode, CancellationToken ct = default)
  {
    Mode = mode;
    Changed?.Invoke();

    try
    {
      await _js.InvokeVoidAsync("liturgBackoffice.setLocalItem", ct, StorageKey, mode.ToString());
    }
    catch (Exception ex) when (ex is InvalidOperationException or JSException or TaskCanceledException)
    {
      // Ignora durante prerendering.
    }
  }

  /// <summary>
  /// Alterna ciclicamente entre Sistema, Pergaminho e Vigília.
  /// </summary>
  public Task CycleAsync(CancellationToken ct = default)
  {
    var next = Mode switch
    {
      BackofficeThemeMode.System => BackofficeThemeMode.Pergaminho,
      BackofficeThemeMode.Pergaminho => BackofficeThemeMode.Vigilia,
      _ => BackofficeThemeMode.System
    };

    return SetModeAsync(next, ct);
  }
}
