namespace Liturg.UI.Razor.Models;

/// <summary>
/// Estado do hub de terços na biblioteca visual.
/// </summary>
public sealed record RosaryHubScreenModel(
  string TodayDaysLabel,
  string TodayTitle,
  string TodayDescription,
  string TodayMysterySetPublicId,
  IReadOnlyList<MysterySetCardModel> MysterySets,
  RosaryResumeCardModel? Resume,
  IReadOnlyList<DevotionalRosaryCardModel> Devotionals);

/// <summary>
/// Cartão de um conjunto de mistérios.
/// </summary>
public sealed record MysterySetCardModel(
  string PublicId,
  string Title,
  string DaysLabel,
  bool IsToday);

/// <summary>
/// Progresso salvo para retomar no hub.
/// </summary>
public sealed record RosaryResumeCardModel(
  string RosaryKindPublicId,
  string? MysterySetPublicId,
  string Title,
  int StepIndex);

/// <summary>
/// Terço devocional (Misericórdia ou São José).
/// </summary>
public sealed record DevotionalRosaryCardModel(
  string PublicId,
  string Title,
  string Subtitle,
  DevotionalAccent Accent);

/// <summary>
/// Cor de destaque do cartão devocional.
/// </summary>
public enum DevotionalAccent
{
  /// <summary>Bordô (primária).</summary>
  Primary,

  /// <summary>Verde (terciária).</summary>
  Tertiary
}