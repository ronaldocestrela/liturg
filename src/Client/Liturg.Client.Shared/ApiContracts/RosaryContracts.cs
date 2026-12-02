namespace Liturg.Client.Shared.ApiContracts;

/// <summary>
/// Resposta JSON de mistérios do dia.
/// </summary>
public sealed record MysteryDayJson(
  string Date,
  MysterySetJson MysterySet,
  IReadOnlyList<MysteryJson> Mysteries);

/// <summary>
/// Conjunto de mistérios na API.
/// </summary>
public sealed record MysterySetJson(
  string Id,
  string Title,
  string ShortTitle,
  string DaysLabel,
  string Description);

/// <summary>
/// Mistério na API.
/// </summary>
public sealed record MysteryJson(
  int Number,
  string Title,
  string ScriptureRef,
  string Fruit,
  string Meditation);

/// <summary>
/// Roteiro completo na API.
/// </summary>
public sealed record RosaryScriptJson(
  RosaryInfoJson Rosary,
  MysterySetJson? MysterySet,
  IReadOnlyList<RosaryStepJson> Steps);

/// <summary>
/// Metadados do terço na API.
/// </summary>
public sealed record RosaryInfoJson(
  string Id,
  string Title,
  string Subtitle,
  string DurationLabel);

/// <summary>
/// Passo do roteiro na API.
/// </summary>
public sealed record RosaryStepJson(
  int Index,
  string SectionLabel,
  string PrayerTitle,
  string PrayerText,
  string BeadKind,
  int DecadeNumber,
  int AveIndexInDecade,
  MysteryJson? Mystery);