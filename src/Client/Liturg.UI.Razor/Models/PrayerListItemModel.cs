namespace Liturg.UI.Razor.Models;

/// <summary>
/// Item da lista de orações.
/// </summary>
public sealed record PrayerListItemModel(
  string Id,
  string Kicker,
  string Title,
  string? LatinTitle);