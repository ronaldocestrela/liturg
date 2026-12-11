using Liturg.Client.Shared.Abstractions;
using Microsoft.JSInterop;

namespace Liturg.Web.Client.Services;

/// <summary>
/// Implementação Web (WASM) de <see cref="IAdSuppressionService"/> que sincroniza o bloqueio do Google AdSense
/// com <c>window.liturgAds.setSuppressed</c> no navegador (ADR-0040).
/// </summary>
public sealed class WebAdSuppressionService(IJSRuntime jsRuntime) : IAdSuppressionService
{
  /// <inheritdoc />
  public bool IsAdsSuppressed { get; private set; }

  /// <inheritdoc />
  public async Task SetAdsSuppressedAsync(bool suppressed, CancellationToken cancellationToken = default)
  {
    IsAdsSuppressed = suppressed;
    try
    {
      await jsRuntime.InvokeVoidAsync("liturgAds.setSuppressed", cancellationToken, suppressed);
    }
    catch (Exception ex) when (ex is JSException or InvalidOperationException)
    {
      // Ignora em contextos sem interop JS (ex.: pré-renderização ou testes isolados).
    }
  }
}
