using Liturg.SharedKernel;

namespace Liturg.Modules.Liturgy.Domain;

/// <summary>
/// Catálogo embutido por dia da semana com tempo litúrgico aproximado.
/// </summary>
public static class FallbackLiturgyCatalog
{
  /// <summary>
  /// Monta a liturgia offline para a data informada.
  /// </summary>
  /// <param name="date">Data litúrgica.</param>
  public static DailyLiturgy For(DateOnly date)
  {
    var season = ApproximateLiturgicalSeason.Detect(date);
    var template = date.DayOfWeek switch
    {
      DayOfWeek.Sunday => FallbackLiturgyWeekTemplates.Sunday(season.Label, season.Color),
      DayOfWeek.Monday => FallbackLiturgyWeekTemplates.Monday(season.Label, season.Color),
      DayOfWeek.Tuesday => FallbackLiturgyWeekTemplates.Tuesday(season.Label, season.Color),
      DayOfWeek.Wednesday => FallbackLiturgyWeekTemplates.Wednesday(season.Label, season.Color),
      DayOfWeek.Thursday => FallbackLiturgyWeekTemplates.Thursday(season.Label, season.Color),
      DayOfWeek.Friday => FallbackLiturgyWeekTemplates.Friday(season.Label, season.Color),
      _ => FallbackLiturgyWeekTemplates.Saturday(season.Label, season.Color)
    };

    return template with
    {
      DateKey = date.ToString("yyyy-MM-dd"),
      FormattedDate = LiturgicalDateText.Format(date),
      DayOfWeekLabel = LiturgicalDateText.Weekday(date),
      CelebrationTitle = $"{LiturgicalDateText.Weekday(date)} • {season.Label}",
      LiturgicalColor = season.Color,
      Origin = LiturgySource.CatalogoOffline
    };
  }
}
