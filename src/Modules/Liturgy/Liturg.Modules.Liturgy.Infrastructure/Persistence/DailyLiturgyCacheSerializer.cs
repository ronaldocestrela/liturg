using System.Text.Json;
using System.Text.Json.Serialization;
using Liturg.Modules.Liturgy.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Liturgy.Infrastructure.Persistence;

/// <summary>
/// Serializa e reidrata <see cref="DailyLiturgy"/> para persistência JSON.
/// </summary>
internal static class DailyLiturgyCacheSerializer
{
  private static readonly JsonSerializerOptions Options = new()
  {
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
  };

  /// <summary>
  /// Grava o agregado em JSON.
  /// </summary>
  public static string ToJson(DailyLiturgy liturgy) =>
    JsonSerializer.Serialize(ToDocument(liturgy), Options);

  /// <summary>
  /// Lê o agregado a partir do JSON armazenado.
  /// </summary>
  public static DailyLiturgy FromJson(string json)
  {
    var document = JsonSerializer.Deserialize<DailyLiturgyCacheDocument>(json, Options)
      ?? throw new InvalidOperationException("Documento de cache inválido.");

    return document.ToDomain();
  }

  private static DailyLiturgyCacheDocument ToDocument(DailyLiturgy liturgy) =>
    new(
      liturgy.DateKey,
      liturgy.FormattedDate,
      liturgy.DayOfWeekLabel,
      liturgy.CelebrationTitle,
      liturgy.LiturgicalColor.DisplayName,
      liturgy.LiturgicalColor.BadgeHex,
      ToReading(liturgy.FirstReading),
      ToPsalm(liturgy.Psalm),
      liturgy.SecondReading is null ? null : ToReading(liturgy.SecondReading),
      ToReading(liturgy.Gospel),
      new LiturgyPrayersDocument(
        liturgy.Prayers.EntranceAntiphon,
        liturgy.Prayers.Collect,
        liturgy.Prayers.Offerings,
        liturgy.Prayers.CommunionAntiphon,
        liturgy.Prayers.AfterCommunion),
      liturgy.Meditation,
      liturgy.Origin.ToString());

  private static LiturgyReadingDocument ToReading(LiturgyReading reading) =>
    new(reading.Reference, reading.Title, reading.Text);

  private static LiturgyPsalmDocument ToPsalm(LiturgyPsalm psalm) =>
    new(psalm.Reference, psalm.Refrain, psalm.Text);

  private sealed record DailyLiturgyCacheDocument(
    string DateKey,
    string FormattedDate,
    string DayOfWeekLabel,
    string CelebrationTitle,
    string LiturgicalColorName,
    string LiturgicalColorHex,
    LiturgyReadingDocument FirstReading,
    LiturgyPsalmDocument Psalm,
    LiturgyReadingDocument? SecondReading,
    LiturgyReadingDocument Gospel,
    LiturgyPrayersDocument Prayers,
    string Meditation,
    string Origin)
  {
    public DailyLiturgy ToDomain()
    {
      var origin = Enum.TryParse<LiturgySource>(Origin, out var parsed)
        ? parsed
        : LiturgySource.CatalogoOffline;

      return new DailyLiturgy(
        DateKey,
        FormattedDate,
        DayOfWeekLabel,
        CelebrationTitle,
        ResolveColor(LiturgicalColorName, LiturgicalColorHex),
        FromReading(FirstReading),
        FromPsalm(Psalm),
        SecondReading is null ? null : FromReading(SecondReading),
        FromReading(Gospel),
        new LiturgyPrayers(
          Prayers.EntranceAntiphon,
          Prayers.Collect,
          Prayers.Offerings,
          Prayers.CommunionAntiphon,
          Prayers.AfterCommunion),
        Meditation,
        origin);
    }
  }

  private sealed record LiturgyReadingDocument(string Reference, string Title, string Text);

  private sealed record LiturgyPsalmDocument(string Reference, string Refrain, string Text);

  private sealed record LiturgyPrayersDocument(
    string EntranceAntiphon,
    string Collect,
    string Offerings,
    string CommunionAntiphon,
    string AfterCommunion);

  private static LiturgyReading FromReading(LiturgyReadingDocument document) =>
    new(document.Reference, document.Title, document.Text);

  private static LiturgyPsalm FromPsalm(LiturgyPsalmDocument document) =>
    new(document.Reference, document.Refrain, document.Text);

  private static LiturgicalColor ResolveColor(string displayName, string badgeHex)
  {
    LiturgicalColor[] known =
    [
      LiturgicalColor.Verde,
      LiturgicalColor.Roxo,
      LiturgicalColor.Branco,
      LiturgicalColor.Vermelho,
      LiturgicalColor.Rosa
    ];

    return known.FirstOrDefault(c =>
      string.Equals(c.DisplayName, displayName, StringComparison.Ordinal)
      && string.Equals(c.BadgeHex, badgeHex, StringComparison.OrdinalIgnoreCase)) ?? LiturgicalColor.Verde;
  }
}