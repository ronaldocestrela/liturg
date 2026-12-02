namespace Liturg.Client.Shared.ApiContracts;

/// <summary>
/// Contrato JSON da liturgia diária (espelho da API, sem referência à Application).
/// </summary>
public sealed record LiturgyDayJson(
  string DateKey,
  string FormattedDate,
  string DayOfWeekLabel,
  string CelebrationTitle,
  LiturgyColorJson LiturgicalColor,
  LiturgyReadingJson FirstReading,
  LiturgyPsalmJson Psalm,
  LiturgyReadingJson? SecondReading,
  LiturgyReadingJson Gospel,
  LiturgyPrayersJson Prayers,
  string Meditation,
  string Origin);

/// <summary>
/// Cor litúrgica na API.
/// </summary>
public sealed record LiturgyColorJson(string DisplayName, string BadgeHex);

/// <summary>
/// Leitura na API.
/// </summary>
public sealed record LiturgyReadingJson(string Reference, string Title, string Text);

/// <summary>
/// Salmo na API.
/// </summary>
public sealed record LiturgyPsalmJson(string Reference, string Refrain, string Text);

/// <summary>
/// Orações da Missa na API.
/// </summary>
public sealed record LiturgyPrayersJson(
  string EntranceAntiphon,
  string Collect,
  string Offerings,
  string CommunionAntiphon,
  string AfterCommunion);