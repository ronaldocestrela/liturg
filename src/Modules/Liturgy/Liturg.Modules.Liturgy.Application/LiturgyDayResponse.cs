using Liturg.Modules.Liturgy.Domain;

namespace Liturg.Modules.Liturgy.Application;

/// <summary>
/// Contrato público da liturgia diária retornado pela API.
/// </summary>
public sealed record LiturgyDayResponse(
  string DateKey,
  string FormattedDate,
  string DayOfWeekLabel,
  string CelebrationTitle,
  LiturgyColorResponse LiturgicalColor,
  LiturgyReadingResponse FirstReading,
  LiturgyPsalmResponse Psalm,
  LiturgyReadingResponse? SecondReading,
  LiturgyReadingResponse Gospel,
  LiturgyPrayersResponse Prayers,
  string Meditation,
  string Origin);

/// <summary>
/// Cor litúrgica normalizada para o selo de 10px.
/// </summary>
public sealed record LiturgyColorResponse(string DisplayName, string BadgeHex);

/// <summary>
/// Leitura bíblica na resposta HTTP.
/// </summary>
public sealed record LiturgyReadingResponse(string Reference, string Title, string Text);

/// <summary>
/// Salmo na resposta HTTP.
/// </summary>
public sealed record LiturgyPsalmResponse(string Reference, string Refrain, string Text);

/// <summary>
/// Orações da Missa na resposta HTTP.
/// </summary>
public sealed record LiturgyPrayersResponse(
  string EntranceAntiphon,
  string Collect,
  string Offerings,
  string CommunionAntiphon,
  string AfterCommunion);

/// <summary>
/// Converte o agregado de domínio para o contrato HTTP.
/// </summary>
public static class LiturgyDayResponseMapping
{
  /// <summary>
  /// Projeta <see cref="DailyLiturgy"/> para a resposta da API.
  /// </summary>
  public static LiturgyDayResponse FromDomain(DailyLiturgy liturgy) =>
    new(
      liturgy.DateKey,
      liturgy.FormattedDate,
      liturgy.DayOfWeekLabel,
      liturgy.CelebrationTitle,
      new LiturgyColorResponse(liturgy.LiturgicalColor.DisplayName, liturgy.LiturgicalColor.BadgeHex),
      ToReading(liturgy.FirstReading),
      ToPsalm(liturgy.Psalm),
      liturgy.SecondReading is null ? null : ToReading(liturgy.SecondReading),
      ToReading(liturgy.Gospel),
      new LiturgyPrayersResponse(
        liturgy.Prayers.EntranceAntiphon,
        liturgy.Prayers.Collect,
        liturgy.Prayers.Offerings,
        liturgy.Prayers.CommunionAntiphon,
        liturgy.Prayers.AfterCommunion),
      liturgy.Meditation,
      liturgy.Origin switch
      {
        LiturgySource.AoVivo => "AoVivo",
        _ => "CatalogoOffline"
      });

  private static LiturgyReadingResponse ToReading(LiturgyReading reading) =>
    new(reading.Reference, reading.Title, reading.Text);

  private static LiturgyPsalmResponse ToPsalm(LiturgyPsalm psalm) =>
    new(psalm.Reference, psalm.Refrain, psalm.Text);
}