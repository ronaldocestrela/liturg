using Liturg.SharedKernel;
using Liturg.UI.Razor.Models;

namespace Liturg.UI.Razor.Samples;

/// <summary>
/// Amostras fictícias em português para pré-visualização da Fase 6.
/// </summary>
public static class UiSampleData
{
  /// <summary>
  /// Liturgia de exemplo com origem ao vivo e cor verde.
  /// </summary>
  public static LiturgyScreenModel LiturgyAoVivo { get; } = new(
    DateLabel: "2 de dezembro de 2026 • Terça-feira",
    CelebrationTitle: "Terça-feira da 1ª Semana do Advento",
    Origin: ContentOriginKind.AoVivo,
    LiturgicalColor: LiturgicalColor.Verde,
    Tabs:
    [
      new LiturgyTabModel("primeira", "1ª Leitura", true),
      new LiturgyTabModel("salmo", "Salmo", false),
      new LiturgyTabModel("evangelho", "Evangelho", false)
    ],
    Reading: new ReadingBlockModel(
      "PRIMEIRA LEITURA • Is 11,1-10",
      "Broto do tronco de Jessé",
      "Sairá uma vara do tronco de Jessé e, do seu rebento, um broto florescerá."),
    Acclamation: new AcclamationModel("Palavra do Senhor.", "Graças a Deus."));

  /// <summary>
  /// Hub de terços com atalho e três tipos.
  /// </summary>
  public static RosaryHubScreenModel RosaryHub { get; } = new(
    TodayMysteryKicker: "TERÇO DE HOJE • TERÇA E SEXTA",
    TodayMysteryTitle: "Mistérios Dolorosos",
    Types:
    [
      new RosaryTypeCardModel("MARIANO", "Santo Terço", "Mistérios do dia"),
      new RosaryTypeCardModel("DEVOCIONAL", "Divina Misericórdia", "Coroa da misericórdia"),
      new RosaryTypeCardModel("DEVOCIONAL", "São José", "Sete dores e sete gozos")
    ]);

  /// <summary>
  /// Player na 3ª conta da 2ª dezena.
  /// </summary>
  public static RosaryPlayerScreenModel RosaryPlayer { get; } = new(
    SectionLabel: "2ª dezena • Ave-Maria",
    StepText: "Santa Maria, Mãe de Deus, rogai por nós pecadores, agora e na hora da nossa morte. Amém.",
    CurrentBeadIndex: 2,
    CurrentDecade: 2,
    TotalSteps: 73,
    CompletedSteps: 15);

  /// <summary>
  /// Lista com itens de exemplo.
  /// </summary>
  public static PrayersListScreenModel PrayersWithItems { get; } = new(
    SearchQuery: "",
    SelectedCategoryId: "MARIANAS",
    CategoryIds: ["TODAS", "MARIANAS", "ESSENCIAIS"],
    Items:
    [
      new PrayerListItemModel("salve_rainha", "MARIANA", "Salve, Rainha"),
      new PrayerListItemModel("memorare", "MARIANA", "Memorare")
    ]);

  /// <summary>
  /// Lista vazia após busca sem resultado.
  /// </summary>
  public static PrayersListScreenModel PrayersEmpty { get; } = new(
    SearchQuery: "xyz",
    SelectedCategoryId: "TODAS",
    CategoryIds: ["TODAS", "MARIANAS"],
    Items: []);
}