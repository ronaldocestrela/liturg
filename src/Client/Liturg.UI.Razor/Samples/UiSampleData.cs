using Liturg.SharedKernel;
using Liturg.UI.Razor.Models;

namespace Liturg.UI.Razor.Samples;

/// <summary>
/// Amostras fictícias em português para pré-visualização da Fase 6.
/// </summary>
public static class UiSampleData
{
  public static LiturgyScreenModel LiturgyAoVivo { get; } = new(
    DateKicker: "Terça-feira • 2 de dezembro de 2026",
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
    Acclamation: new AcclamationModel("Palavra do Senhor.", "Graças a Deus."),
    Meditation: "A vigilância cristã não nasce do medo, mas do amor desperto de quem espera o Amado.",
    TodayRosaryMysteryTitle: "Mistérios Dolorosos",
    IsSelectedDateToday: true);

  public static RosaryHubScreenModel RosaryHub { get; } = new(
    TodayDaysLabel: "Terças e Sextas",
    TodayTitle: "Mistérios Dolorosos",
    TodayDescription: "O amor redentor de Cristo em Sua Paixão e Cruz.",
    TodayMysterySetPublicId: "DOLOROSOS",
    MysterySets:
    [
      new MysterySetCardModel("GOZOSOS", "Mistérios Gozosos", "Segundas e Sábados", false),
      new MysterySetCardModel("DOLOROSOS", "Mistérios Dolorosos", "Terças e Sextas", true),
      new MysterySetCardModel("GLORIOSOS", "Mistérios Gloriosos", "Quartas e Domingos", false),
      new MysterySetCardModel("LUMINOSOS", "Mistérios Luminosos", "Quintas-feiras", false)
    ],
    Resume: null,
    Devotionals:
    [
      new DevotionalRosaryCardModel(
        "DIVINA_MISERICORDIA",
        "Terço da Misericórdia",
        "Revelado a Santa Faustina • Hora da Misericórdia (15h)",
        DevotionalAccent.Primary),
      new DevotionalRosaryCardModel(
        "SAO_JOSE",
        "Terço de São José",
        "Devoção ao Patrono da Igreja",
        DevotionalAccent.Tertiary)
    ]);

  public static RosaryPlayerScreenModel RosaryPlayer { get; } = new(
    HeaderTitle: "Santo Terço",
    CurrentStepNumber: 16,
    TotalSteps: 73,
    SectionLabel: "2ª dezena • Ave-Maria",
    PrayerTitle: "Ave-Maria",
    StepText: "Santa Maria, Mãe de Deus, rogai por nós pecadores, agora e na hora da nossa morte. Amém.",
    Mystery: new RosaryMysteryPillModel(1, "Lc 1,26-38", "A Anunciação", "Humildade"),
    CurrentBeadIndex: 2,
    CurrentDecade: 2,
    CompletedSteps: 15,
    CanGoBack: true);

  public static PrayersListScreenModel PrayersWithItems { get; } = new(
    SearchQuery: "",
    SelectedCategoryId: "MARIANAS",
    CategoryChips:
    [
      new CategoryChipModel("TODAS", "Todas"),
      new CategoryChipModel("MARIANAS", "Marianas"),
      new CategoryChipModel("ESSENCIAIS", "Essenciais")
    ],
    Items:
    [
      new PrayerListItemModel("salve_rainha", "MARIANA", "Salve, Rainha", "Salve, Regina"),
      new PrayerListItemModel("memorare", "MARIANA", "Memorare", "Memorare")
    ]);

  public static PrayersListScreenModel PrayersEmpty { get; } = new(
    SearchQuery: "xyz",
    SelectedCategoryId: "TODAS",
    CategoryChips:
    [
      new CategoryChipModel("TODAS", "Todas"),
      new CategoryChipModel("MARIANAS", "Marianas")
    ],
    Items: []);
}