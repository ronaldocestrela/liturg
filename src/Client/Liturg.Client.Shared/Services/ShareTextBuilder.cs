using Liturg.UI.Razor;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Monta textos compartilháveis com CTA contextual e link oficial do LITURG.
/// </summary>
public static class ShareTextBuilder
{
  /// <summary>
  /// Constrói o texto compartilhável de uma oração individual.
  /// </summary>
  public static string BuildPrayer(string title, string text) =>
    $"{title}\n\n{text}\n\n{ProductMark.PrayerShareFooter}";

  /// <summary>
  /// Constrói o texto compartilhável ao concluir um terço.
  /// </summary>
  public static string BuildRosaryCompletion(string rosaryTitle, string? mysterySetTitle = null)
  {
    var trimmedTitle = rosaryTitle.Trim();
    var article = trimmedTitle.StartsWith("Mistérios", StringComparison.OrdinalIgnoreCase)
      ? "os"
      : "o";
    var subject = string.IsNullOrWhiteSpace(mysterySetTitle)
      ? $"{article} {trimmedTitle}"
      : $"{article} {trimmedTitle} ({mysterySetTitle.Trim()})";

    return $"Acabei de rezar {subject}.\nQue a paz de Cristo permaneça em seu coração.\n\n{ProductMark.RosaryShareFooter}";
  }

  /// <summary>
  /// Constrói o convite compartilhável para os mistérios do dia no Hub de Terços.
  /// </summary>
  public static string BuildRosaryHubInvite(
    string todayTitle,
    string todayDaysLabel,
    string todayDescription)
  {
    var trimmedTitle = todayTitle.Trim();
    var trimmedDays = todayDaysLabel.Trim();
    var headline = string.IsNullOrWhiteSpace(trimmedDays)
      ? $"Hoje é dia de meditar os {trimmedTitle}."
      : $"Hoje é dia de meditar os {trimmedTitle} ({trimmedDays}).";

    var trimmedDescription = todayDescription.Trim();
    return string.IsNullOrWhiteSpace(trimmedDescription)
      ? $"{headline}\n\n{ProductMark.RosaryShareFooter}"
      : $"{headline}\n{trimmedDescription}\n\n{ProductMark.RosaryShareFooter}";
  }
}
