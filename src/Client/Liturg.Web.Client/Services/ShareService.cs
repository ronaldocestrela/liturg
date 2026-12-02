using Liturg.UI.Razor;
using Microsoft.JSInterop;

namespace Liturg.Web.Client.Services;

/// <summary>
/// Compartilha texto via Web Share API ou área de transferência.
/// </summary>
public sealed class ShareService(IJSRuntime js)
{
  /// <summary>
  /// Compartilha liturgia de uma seção.
  /// </summary>
  public Task ShareLiturgyAsync(string text) =>
    ShareAsync("Liturgia Diária — LITURG", text);

  /// <summary>
  /// Compartilha oração.
  /// </summary>
  public Task SharePrayerAsync(string title, string text) =>
    ShareAsync(title, $"{title}\n\n{text}\n\n{ProductMark.ShareSignature}");

  private async Task ShareAsync(string title, string text)
  {
    await js.InvokeVoidAsync("liturgShare.share", title, text);
  }
}