using Liturg.Modules.Liturgy.Domain;
using Liturg.Modules.Rosary.Domain;
using Liturg.SharedKernel;
using Liturg.UI.Razor.Models;
using Liturg.Client.Shared.ApiContracts;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Converte liturgia (domínio ou JSON da API) para modelos da biblioteca visual.
/// </summary>
public static class LiturgyUiMapper
{
  private static readonly DateOnly ClockFallbackToday = DateOnly.FromDateTime(DateTime.UtcNow);
  /// <summary>
  /// Projeta a liturgia de domínio para a tela, com aba selecionada.
  /// </summary>
  public static LiturgyScreenModel FromDomain(
    DailyLiturgy liturgy,
    DateOnly date,
    string selectedTabId,
    bool isSelectedDateToday)
  {
    var todayRosaryTitle = RosaryDefinitions.ForSet(MysterySetForDate.Resolve(date)).Title;
    return Build(
      $"{liturgy.DayOfWeekLabel} • {liturgy.FormattedDate}",
      liturgy.CelebrationTitle,
      ToOrigin(liturgy.Origin),
      liturgy.LiturgicalColor,
      liturgy.Meditation,
      todayRosaryTitle,
      isSelectedDateToday,
      liturgy,
      selectedTabId);
  }

  /// <summary>
  /// Projeta JSON da API para a tela.
  /// </summary>
  public static LiturgyScreenModel FromJson(
    LiturgyDayJson json,
    string selectedTabId,
    bool isSelectedDateToday)
  {
    var color = LiturgicalColor.FromRaw(json.LiturgicalColor.DisplayName);
    var origin = string.Equals(json.Origin, "AoVivo", StringComparison.OrdinalIgnoreCase)
      ? ContentOriginKind.AoVivo
      : ContentOriginKind.CatalogoOffline;

    var date = DateOnly.TryParse(json.DateKey, out var parsedKey)
      ? parsedKey
      : ClockFallbackToday;
    var todayRosaryTitle = RosaryDefinitions.ForSet(MysterySetForDate.Resolve(date)).Title;

    return Build(
      $"{json.DayOfWeekLabel} • {json.FormattedDate}",
      json.CelebrationTitle,
      origin,
      color,
      json.Meditation,
      todayRosaryTitle,
      isSelectedDateToday,
      json,
      selectedTabId);
  }

  private static LiturgyScreenModel Build(
    string dateKicker,
    string celebrationTitle,
    ContentOriginKind origin,
    LiturgicalColor color,
    string meditation,
    string todayRosaryTitle,
    bool isSelectedDateToday,
    object source,
    string selectedTabId)
  {
    var tabs = BuildTabs(source, selectedTabId);
    var (reading, acclamation) = BuildReading(source, selectedTabId);

    return new LiturgyScreenModel(
      dateKicker,
      celebrationTitle,
      origin,
      color,
      tabs,
      reading,
      acclamation,
      meditation,
      todayRosaryTitle,
      isSelectedDateToday);
  }

  private static IReadOnlyList<LiturgyTabModel> BuildTabs(object source, string selectedTabId)
  {
    var hasSecond = source switch
    {
      DailyLiturgy d => d.SecondReading is not null,
      LiturgyDayJson j => j.SecondReading is not null,
      _ => false
    };

    var items = new List<LiturgyTabModel>
    {
      Tab("primeira", "1ª Leitura", selectedTabId),
      Tab("salmo", "Salmo", selectedTabId)
    };

    if (hasSecond)
    {
      items.Add(Tab("segunda", "2ª Leitura", selectedTabId));
    }

    items.Add(Tab("evangelho", "Evangelho", selectedTabId));
    items.Add(Tab("oracoes", "Orações da Missa", selectedTabId));
    return items;
  }

  private static LiturgyTabModel Tab(string id, string label, string selectedTabId) =>
    new(id, label, string.Equals(id, selectedTabId, StringComparison.Ordinal));

  private static (ReadingBlockModel Reading, AcclamationModel? Acclamation) BuildReading(object source, string tabId)
  {
    return tabId switch
    {
      "salmo" => (
        new ReadingBlockModel(
          "SALMO RESPONSORIAL",
          GetPsalmRefrain(source),
          GetPsalmText(source),
          PsalmRefrain: GetPsalmRefrain(source),
          UseCapitular: false),
        null),
      "segunda" => (
        new ReadingBlockModel(
          $"2ª LEITURA • {GetSecondRef(source)}",
          GetSecondTitle(source),
          GetSecondText(source)),
        new AcclamationModel("Palavra do Senhor.", "Graças a Deus.")),
      "evangelho" => (
        new ReadingBlockModel(
          $"EVANGELHO • {GetGospelRef(source)}",
          GetGospelTitle(source),
          GetGospelText(source),
          ShowGospelHonorific: true),
        new AcclamationModel("Palavra da Salvação.", "Glória a vós, Senhor.")),
      "oracoes" => (
        new ReadingBlockModel(
          "ORAÇÃO DO DIA",
          "Coleta",
          GetCollect(source),
          UseCapitular: false,
          FormatVerseNumbers: false),
        null),
      _ => (
        new ReadingBlockModel(
          $"1ª LEITURA • {GetFirstRef(source)}",
          GetFirstTitle(source),
          GetFirstText(source)),
        new AcclamationModel("Palavra do Senhor.", "Graças a Deus."))
    };
  }

  private static string GetFirstRef(object s) => s switch
  {
    DailyLiturgy d => d.FirstReading.Reference,
    LiturgyDayJson j => j.FirstReading.Reference,
    _ => string.Empty
  };

  private static string GetFirstTitle(object s) => s switch
  {
    DailyLiturgy d => d.FirstReading.Title,
    LiturgyDayJson j => j.FirstReading.Title,
    _ => string.Empty
  };

  private static string GetFirstText(object s) => s switch
  {
    DailyLiturgy d => d.FirstReading.Text,
    LiturgyDayJson j => j.FirstReading.Text,
    _ => string.Empty
  };

  private static string GetPsalmRefrain(object s) => s switch
  {
    DailyLiturgy d => d.Psalm.Refrain,
    LiturgyDayJson j => j.Psalm.Refrain,
    _ => string.Empty
  };

  private static string GetPsalmText(object s) => s switch
  {
    DailyLiturgy d => $"{d.Psalm.Reference}\n\n{d.Psalm.Text}",
    LiturgyDayJson j => $"{j.Psalm.Reference}\n\n{j.Psalm.Text}",
    _ => string.Empty
  };

  private static string GetSecondRef(object s) => s switch
  {
    DailyLiturgy d => d.SecondReading?.Reference ?? string.Empty,
    LiturgyDayJson j => j.SecondReading?.Reference ?? string.Empty,
    _ => string.Empty
  };

  private static string GetSecondTitle(object s) => s switch
  {
    DailyLiturgy d => d.SecondReading?.Title ?? string.Empty,
    LiturgyDayJson j => j.SecondReading?.Title ?? string.Empty,
    _ => string.Empty
  };

  private static string GetSecondText(object s) => s switch
  {
    DailyLiturgy d => d.SecondReading?.Text ?? string.Empty,
    LiturgyDayJson j => j.SecondReading?.Text ?? string.Empty,
    _ => string.Empty
  };

  private static string GetGospelRef(object s) => s switch
  {
    DailyLiturgy d => d.Gospel.Reference,
    LiturgyDayJson j => j.Gospel.Reference,
    _ => string.Empty
  };

  private static string GetGospelTitle(object s) => s switch
  {
    DailyLiturgy d => d.Gospel.Title,
    LiturgyDayJson j => j.Gospel.Title,
    _ => string.Empty
  };

  private static string GetGospelText(object s) => s switch
  {
    DailyLiturgy d => d.Gospel.Text,
    LiturgyDayJson j => j.Gospel.Text,
    _ => string.Empty
  };

  private static string GetCollect(object s) => s switch
  {
    DailyLiturgy d => d.Prayers.Collect,
    LiturgyDayJson j => j.Prayers.Collect,
    _ => string.Empty
  };

  private static ContentOriginKind ToOrigin(LiturgySource origin) =>
    origin == LiturgySource.AoVivo ? ContentOriginKind.AoVivo : ContentOriginKind.CatalogoOffline;
}