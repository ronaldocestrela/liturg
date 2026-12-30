using Liturg.Modules.Liturgy.Domain;
using Liturg.UI.Razor;
using Liturg.Client.Shared.ApiContracts;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Monta o texto compartilhável de uma seção da liturgia.
/// </summary>
public static class LiturgyShareText
{
  /// <summary>
  /// Constrói o texto puro encerrado com a assinatura LITURG.
  /// </summary>
  public static string Build(object source, string tabId)
  {
    var header = GetHeader(source);
    var body = tabId switch
    {
      "salmo" => $"Salmo Responsorial ({GetPsalmRef(source)})\nR. {GetPsalmRefrain(source)}\n\n{GetPsalmBody(source)}",
      "segunda" => $"2ª Leitura ({GetSecondRef(source)})\n{GetSecondText(source)}",
      "evangelho" => $"Evangelho ({GetGospelRef(source)})\n{GetGospelText(source)}",
      "oracoes" => $"Oração do Dia:\n{GetCollect(source)}",
      _ => $"1ª Leitura ({GetFirstRef(source)})\n{GetFirstText(source)}"
    };

    return $"{header}\n\n{body}\n\n{ProductMark.LiturgyShareFooter}";
  }

  private static string GetHeader(object source) => source switch
  {
    DailyLiturgy d => $"{d.CelebrationTitle} ({d.FormattedDate})",
    LiturgyDayJson j => $"{j.CelebrationTitle} ({j.FormattedDate})",
    _ => string.Empty
  };

  private static string GetFirstRef(object s) => s switch
  {
    DailyLiturgy d => d.FirstReading.Reference,
    LiturgyDayJson j => j.FirstReading.Reference,
    _ => string.Empty
  };

  private static string GetFirstText(object s) => s switch
  {
    DailyLiturgy d => d.FirstReading.Text,
    LiturgyDayJson j => j.FirstReading.Text,
    _ => string.Empty
  };

  private static string GetPsalmRef(object s) => s switch
  {
    DailyLiturgy d => d.Psalm.Reference,
    LiturgyDayJson j => j.Psalm.Reference,
    _ => string.Empty
  };

  private static string GetPsalmRefrain(object s) => s switch
  {
    DailyLiturgy d => d.Psalm.Refrain,
    LiturgyDayJson j => j.Psalm.Refrain,
    _ => string.Empty
  };

  private static string GetPsalmBody(object s) => s switch
  {
    DailyLiturgy d => d.Psalm.Text,
    LiturgyDayJson j => j.Psalm.Text,
    _ => string.Empty
  };

  private static string GetSecondRef(object s) => s switch
  {
    DailyLiturgy d => d.SecondReading?.Reference ?? string.Empty,
    LiturgyDayJson j => j.SecondReading?.Reference ?? string.Empty,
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
}