using Liturg.Client.Shared.Abstractions;
using Liturg.UI.Razor;
using MauiShare = Microsoft.Maui.ApplicationModel.DataTransfer.Share;

namespace Liturg.Mobile.Services;

/// <summary>
/// Compartilhamento nativo no MAUI.
/// </summary>
public sealed class MauiShareService : IShareService
{
  /// <inheritdoc />
  public async Task ShareLiturgyAsync(string text) =>
    await MauiShare.RequestAsync(new ShareTextRequest
    {
      Title = "Liturgia Diária — LITURG",
      Text = text
    });

  /// <inheritdoc />
  public async Task SharePrayerAsync(string title, string text) =>
    await MauiShare.RequestAsync(new ShareTextRequest
    {
      Title = title,
      Text = $"{title}\n\n{text}\n\n{ProductMark.ShareSignature}"
    });
}