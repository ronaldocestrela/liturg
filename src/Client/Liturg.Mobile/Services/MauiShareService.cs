using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using MauiShare = Microsoft.Maui.ApplicationModel.DataTransfer.Share;

namespace Liturg.Mobile.Services;

/// <summary>
/// Compartilhamento nativo no MAUI.
/// </summary>
public sealed class MauiShareService : IShareService
{
  /// <inheritdoc />
  public Task ShareLiturgyAsync(string text) =>
    ShareTextAsync("Liturgia Diária — LITURG", text);

  /// <inheritdoc />
  public Task SharePrayerAsync(string title, string text) =>
    ShareTextAsync(title, ShareTextBuilder.BuildPrayer(title, text));

  /// <inheritdoc />
  public async Task ShareTextAsync(string title, string text) =>
    await MauiShare.RequestAsync(new ShareTextRequest
    {
      Title = title,
      Text = text
    });
}