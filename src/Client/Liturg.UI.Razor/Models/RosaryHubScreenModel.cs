namespace Liturg.UI.Razor.Models;

/// <summary>
/// Estado do hub de terços na biblioteca visual.
/// </summary>
public sealed record RosaryHubScreenModel(
  string TodayMysteryKicker,
  string TodayMysteryTitle,
  IReadOnlyList<RosaryTypeCardModel> Types);

/// <summary>
/// Cartão de um tipo de terço no hub.
/// </summary>
public sealed record RosaryTypeCardModel(string Kicker, string Title, string Subtitle);