using Liturg.Modules.Liturgy.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Liturgy.Application;

/// <summary>
/// Regras de fusão entre resposta ao vivo e catálogo embutido.
/// </summary>
internal static class LiturgyLiveMerge
{
  /// <summary>
  /// Verifica se a API trouxe o mínimo para exibição ao vivo (1ª leitura e Evangelho).
  /// </summary>
  public static bool HasMandatoryReadings(LiveLiturgyPayload payload) =>
    !string.IsNullOrWhiteSpace(payload.FirstReading?.Text) &&
    !string.IsNullOrWhiteSpace(payload.Gospel?.Text);

  /// <summary>
  /// Monta <see cref="DailyLiturgy"/> ao vivo completando vazios com o catálogo.
  /// </summary>
  public static DailyLiturgy Merge(DateOnly date, DailyLiturgy catalog, LiveLiturgyPayload live)
  {
    var first = live.FirstReading!;
    var gospel = live.Gospel!;
    var psalm = live.Psalm;

    var second = live.SecondReading is { Text: not null and not "" } sec
      ? new LiturgyReading(
        sec.Reference ?? string.Empty,
        string.IsNullOrWhiteSpace(sec.Title) ? "Segunda Leitura" : sec.Title,
        sec.Text.Trim())
      : null;

    var livePrayers = live.Prayers;
    var prayers = new LiturgyPrayers(
      FirstNonBlank(livePrayers?.EntranceAntiphon, catalog.Prayers.EntranceAntiphon),
      FirstNonBlank(livePrayers?.Collect, catalog.Prayers.Collect),
      FirstNonBlank(livePrayers?.Offerings, catalog.Prayers.Offerings),
      FirstNonBlank(livePrayers?.CommunionAntiphon, catalog.Prayers.CommunionAntiphon),
      FirstNonBlank(livePrayers?.AfterCommunion, catalog.Prayers.AfterCommunion));

    return catalog with
    {
      CelebrationTitle = FirstNonBlank(live.CelebrationTitle, catalog.CelebrationTitle),
      LiturgicalColor = LiturgicalColor.FromRaw(live.RawColor),
      FirstReading = new LiturgyReading(
        FirstNonBlank(first.Reference, catalog.FirstReading.Reference),
        FirstNonBlank(first.Title, catalog.FirstReading.Title),
        first.Text!.Trim()),
      Psalm = new LiturgyPsalm(
        FirstNonBlank(psalm?.Reference, catalog.Psalm.Reference),
        FirstNonBlank(psalm?.Refrain, catalog.Psalm.Refrain),
        string.IsNullOrWhiteSpace(psalm?.Text) ? catalog.Psalm.Text : psalm.Text.Trim()),
      SecondReading = second,
      Gospel = new LiturgyReading(
        FirstNonBlank(gospel.Reference, catalog.Gospel.Reference),
        FirstNonBlank(gospel.Title, catalog.Gospel.Title),
        gospel.Text!.Trim()),
      Prayers = prayers,
      Meditation = catalog.Meditation,
      Origin = LiturgySource.AoVivo
    };
  }

  private static string FirstNonBlank(string? preferred, string fallback) =>
    string.IsNullOrWhiteSpace(preferred) ? fallback : preferred.Trim();
}