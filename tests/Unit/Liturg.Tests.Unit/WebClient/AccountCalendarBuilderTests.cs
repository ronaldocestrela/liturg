using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Liturg.UI.Razor.Models;
using Xunit;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Testes unitários para o construtor do calendário devocional em <c>/conta</c>.
/// </summary>
public sealed class AccountCalendarBuilderTests
{
  /// <summary>
  /// Unifica terços concluídos, leituras diárias e orações feitas na grade mensal e no detalhe do dia.
  /// </summary>
  [Fact]
  public void Build_unifica_tercos_leituras_e_oracoes_no_mes_e_dia_selecionado()
  {
    var today = new DateOnly(2026, 12, 7);
    var rosaries = new List<LocalRosaryCompletion>
    {
      new(
        Guid.NewGuid(),
        "SANTO_TERCO",
        "GOZOSOS",
        new DateTimeOffset(2026, 12, 7, 18, 15, 0, TimeSpan.Zero)),
      new(
        Guid.NewGuid(),
        "DIVINA_MISERICORDIA",
        "GOZOSOS",
        new DateTimeOffset(2026, 12, 3, 15, 0, 0, TimeSpan.Zero))
    };

    var activities = new List<LocalDevotionalActivity>
    {
      new(
        Guid.NewGuid(),
        IDevotionalActivityStore.LiturgyKind,
        today,
        null,
        "Segunda-feira da 2ª Semana do Advento",
        new DateTimeOffset(2026, 12, 7, 7, 30, 0, TimeSpan.Zero)),
      new(
        Guid.NewGuid(),
        IDevotionalActivityStore.PrayerKind,
        today,
        "pai_nosso",
        "Pai Nosso",
        new DateTimeOffset(2026, 12, 7, 12, 5, 0, TimeSpan.Zero))
    };

    var model = AccountCalendarBuilder.Build(
      year: 2026,
      month: 12,
      selectedDate: today,
      today: today,
      rosaryCompletions: rosaries,
      devotionalActivities: activities,
      timeZone: TimeZoneInfo.Utc);

    Assert.Equal("Dezembro de 2026", model.MonthTitle);
    Assert.Equal("7 de dezembro de 2026", model.SelectedDateLabel);
    Assert.True(model.IsCurrentMonthToday);
    Assert.Equal(2, model.ActiveDaysCount);
    Assert.Equal(1, model.LiturgyCount);
    Assert.Equal(2, model.RosaryCount);
    Assert.Equal(1, model.PrayerCount);
    Assert.Equal(0, model.Days.Count % 7);

    var day7 = Assert.Single(model.Days, d => d.Date == today);
    Assert.True(day7.IsToday);
    Assert.True(day7.IsSelected);
    Assert.True(day7.HasLiturgy);
    Assert.True(day7.HasRosary);
    Assert.True(day7.HasPrayer);
    Assert.Equal(3, day7.ActivityCount);

    Assert.Equal(3, model.SelectedDayActivities.Count);
    Assert.Equal(AccountCalendarActivityKind.Terco, model.SelectedDayActivities[0].Kind);
    Assert.Equal("Santo Terço • Mistérios Gozosos", model.SelectedDayActivities[0].Title);
    Assert.Equal("18:15", model.SelectedDayActivities[0].TimeLabel);
    Assert.Equal(AccountCalendarActivityKind.Oracao, model.SelectedDayActivities[1].Kind);
    Assert.Equal(AccountCalendarActivityKind.LeituraDiaria, model.SelectedDayActivities[2].Kind);
  }

  /// <summary>
  /// Retorna lista vazia de atividades quando o dia selecionado não possui registros.
  /// </summary>
  [Fact]
  public void Build_dia_sem_atividades_retorna_lista_vazia()
  {
    var today = new DateOnly(2026, 12, 7);
    var selected = new DateOnly(2026, 12, 2);

    var model = AccountCalendarBuilder.Build(
      year: 2026,
      month: 12,
      selectedDate: selected,
      today: today,
      rosaryCompletions: [],
      devotionalActivities: [],
      timeZone: TimeZoneInfo.Utc);

    Assert.False(model.IsCurrentMonthToday);
    Assert.Equal(0, model.ActiveDaysCount);
    Assert.Empty(model.SelectedDayActivities);
  }

  /// <summary>
  /// Mapeia atividades DESAFIO_BIBLIA no calendário, contabiliza o 4º indicador mensal e deduplica pelo Guid determinístico.
  /// </summary>
  [Fact]
  public void Build_inclui_desafio_da_biblia_e_deduplica_por_id_deterministico()
  {
    var today = new DateOnly(2026, 12, 29);
    var cycleId = new Guid("22222222-3333-4444-5555-666666666666");
    var entry = BibleDevotionalActivityFactory.CreateEntry(
      cycleId,
      12,
      today,
      [new BibleDayChapterLabel("Gn", 37), new BibleDayChapterLabel("Gn", 40)],
      new DateTimeOffset(2026, 12, 29, 15, 45, 0, TimeSpan.Zero));

    // Mesmo dia repetido com o mesmo Guid determinístico deve aparecer uma única vez.
    var model = AccountCalendarBuilder.Build(
      year: 2026,
      month: 12,
      selectedDate: today,
      today: today,
      rosaryCompletions: [],
      devotionalActivities: [entry, entry],
      timeZone: TimeZoneInfo.Utc);

    Assert.Equal(1, model.ActiveDaysCount);
    Assert.Equal(1, model.BibleChallengeCount);

    var day29 = Assert.Single(model.Days, d => d.Date == today);
    Assert.True(day29.HasBibleChallenge);
    Assert.Equal(1, day29.ActivityCount);

    var item = Assert.Single(model.SelectedDayActivities);
    Assert.Equal(AccountCalendarActivityKind.DesafioBiblia, item.Kind);
    Assert.Equal("Desafio da Bíblia", item.KindLabel);
    Assert.Equal("Desafio da Bíblia — Dia 12 (Gn 37–40)", item.Title);
    Assert.Equal("15:45", item.TimeLabel);
    Assert.Equal($"biblia:{cycleId:D}:dia-12", item.ReferenceId);
  }
}
