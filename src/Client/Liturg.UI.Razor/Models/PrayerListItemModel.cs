namespace Liturg.UI.Razor.Models;

/// <summary>
/// Item resumido na lista de orações.
/// </summary>
public sealed record PrayerListItemModel(string Id, string Kicker, string Title);