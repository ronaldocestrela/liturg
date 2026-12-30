using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Microsoft.JSInterop;

namespace Liturg.Web.Client.Services;

/// <summary>
/// Compartilha texto via Web Share API ou área de transferência.
/// </summary>
public sealed class ShareService(IJSRuntime js, ShareFeedbackService feedback) : IShareService
{
  private const string CopiedMessage = "Copiado para a área de transferência";

  /// <inheritdoc />
  public Task ShareLiturgyAsync(string text) =>
    ShareTextAsync("Liturgia Diária — LITURG", text);

  /// <inheritdoc />
  public Task SharePrayerAsync(string title, string text) =>
    ShareTextAsync(title, ShareTextBuilder.BuildPrayer(title, text));

  /// <inheritdoc />
  public async Task ShareTextAsync(string title, string text)
  {
    var outcome = await js.InvokeAsync<string>("liturgShare.share", title, text);
    if (string.Equals(outcome, "copied", StringComparison.OrdinalIgnoreCase))
    {
      feedback.Show(CopiedMessage);
    }
  }
}