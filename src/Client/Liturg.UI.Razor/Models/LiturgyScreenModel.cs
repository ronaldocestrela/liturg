using Liturg.SharedKernel;

namespace Liturg.UI.Razor.Models;

/// <summary>
/// Estado apresentado na tela de liturgia.
/// </summary>
public sealed record LiturgyScreenModel(
  string DateKicker,
  string CelebrationTitle,
  ContentOriginKind Origin,
  LiturgicalColor LiturgicalColor,
  IReadOnlyList<LiturgyTabModel> Tabs,
  ReadingBlockModel Reading,
  AcclamationModel? Acclamation,
  string? Meditation,
  string TodayRosaryMysteryTitle,
  bool IsSelectedDateToday);