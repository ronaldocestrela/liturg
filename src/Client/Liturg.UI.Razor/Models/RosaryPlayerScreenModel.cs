namespace Liturg.UI.Razor.Models;

/// <summary>
/// Estado do player de terço com posição da conta e progresso.
/// </summary>
public sealed record RosaryPlayerScreenModel(
  string HeaderTitle,
  int CurrentStepNumber,
  int TotalSteps,
  string SectionLabel,
  string PrayerTitle,
  string StepText,
  RosaryMysteryPillModel? Mystery,
  int CurrentBeadIndex,
  int CurrentDecade,
  int CompletedSteps,
  bool CanGoBack);

/// <summary>
/// Pílula de contexto do mistério ativo no player.
/// </summary>
public sealed record RosaryMysteryPillModel(
  int Number,
  string ScriptureRef,
  string Title,
  string? Fruit);