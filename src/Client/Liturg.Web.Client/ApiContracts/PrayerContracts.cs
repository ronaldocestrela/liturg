namespace Liturg.Web.Client.ApiContracts;

/// <summary>
/// Oração na resposta HTTP.
/// </summary>
public sealed record PrayerJson(
  string Id,
  string Title,
  string Subtitle,
  string CategoryId,
  string CategoryLabel,
  string? LatinTitle,
  string Text);

/// <summary>
/// Lista de orações na resposta HTTP.
/// </summary>
public sealed record PrayerListJson(IReadOnlyList<PrayerJson> Items);