using Liturg.SharedKernel;

namespace Liturg.Modules.Liturgy.Domain;

/// <summary>
/// Agregado da liturgia de um dia civil, com leituras, orações e origem do conteúdo.
/// </summary>
public sealed record DailyLiturgy(
  string DateKey,
  string FormattedDate,
  string DayOfWeekLabel,
  string CelebrationTitle,
  LiturgicalColor LiturgicalColor,
  LiturgyReading FirstReading,
  LiturgyPsalm Psalm,
  LiturgyReading? SecondReading,
  LiturgyReading Gospel,
  LiturgyPrayers Prayers,
  string Meditation,
  LiturgySource Origin);