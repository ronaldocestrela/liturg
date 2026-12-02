namespace Liturg.UI.Razor.Models;

/// <summary>
/// Estado do player de terço com posição da conta e progresso.
/// </summary>
public sealed record RosaryPlayerScreenModel(
  string SectionLabel,
  string StepText,
  int CurrentBeadIndex,
  int CurrentDecade,
  int TotalSteps,
  int CompletedSteps);