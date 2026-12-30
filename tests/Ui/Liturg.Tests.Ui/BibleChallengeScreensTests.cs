using Bunit;
using Liturg.UI.Razor.Models;
using Liturg.UI.Razor.Screens;
using Xunit;

namespace Liturg.Tests.Ui;

/// <summary>
/// Testes de componentes Blazor (bUnit) para a experiência do Desafio da Bíblia em 1 Ano (<c>/biblia</c>)
/// e para os cartões de atalho nas telas de Liturgia e Conta.
/// </summary>
public sealed class BibleChallengeScreensTests : BunitContext
{
  /// <summary>
  /// Visitantes deslogados visualizam a apresentação sóbria (73 livros, 365 dias) e o CTA para /conta.
  /// </summary>
  [Fact]
  public void GuestScreen_exibe_apresentacao_e_dispara_callback_de_login()
  {
    var clicked = false;
    var cut = Render<BibleChallengeGuestScreen>(parameters => parameters
      .Add(p => p.OnSignInRequested, () => clicked = true));

    Assert.Contains("73 livros", cut.Markup, StringComparison.OrdinalIgnoreCase);
    Assert.Contains("365 dias", cut.Markup, StringComparison.OrdinalIgnoreCase);

    cut.Find("[data-bible-action='guest-sign-in']").Click();
    Assert.True(clicked);
  }

  /// <summary>
  /// Usuário autenticado sem ciclo ativo visualiza o setup inicial com data prevista de término e inicia o desafio.
  /// </summary>
  [Fact]
  public void SetupScreen_exibe_termino_previsto_e_dispara_inicio()
  {
    var started = false;
    var model = new BibleChallengeSetupModel(
      SelectedStartDate: new DateOnly(2026, 1, 1),
      EstimatedEndDateText: "31 de dezembro de 2026",
      PreviousCyclesCount: 1,
      CompletedCyclesCount: 1);

    var cut = Render<BibleChallengeSetupScreen>(parameters => parameters
      .Add(p => p.Model, model)
      .Add(p => p.OnStartChallenge, () => started = true));

    Assert.Equal("31 de dezembro de 2026", cut.Find("[data-bible-setup-end-date]").TextContent.Trim());

    cut.Find("[data-bible-action='start-challenge']").Click();
    Assert.True(started);
  }

  /// <summary>
  /// Na tela ativa, renderiza progresso, versículos numerados, marcação individual de capítulo e conclusão do dia.
  /// </summary>
  [Fact]
  public void ActiveScreen_leitura_de_hoje_marca_capitulo_e_conclui_dia()
  {
    (int CanonicalIndex, bool IsCompleted)? toggled = null;
    var dayCompleted = false;

    var model = BuildActiveModel();
    var cut = Render<BibleChallengeScreen>(parameters => parameters
      .Add(p => p.Model, model)
      .Add(p => p.OnToggleChapter, payload => toggled = payload)
      .Add(p => p.OnCompleteViewingDay, () => dayCompleted = true));

    Assert.Contains("10", cut.Find("[data-bible-progress-summary]").TextContent);
    Assert.NotEmpty(cut.FindAll("sup.reading-verse-number"));

    cut.Find("[data-bible-chapter-toggle='1']").Change(true);
    Assert.Equal((1, true), toggled);

    cut.Find("[data-bible-action='complete-day']").Click();
    Assert.True(dayCompleted);
  }

  /// <summary>
  /// Em modo offline, exibe o selo Modo offline e desabilita a conclusão do dia.
  /// </summary>
  [Fact]
  public void ActiveScreen_em_modo_offline_exibe_selo_offline_e_bloqueia_mutacao()
  {
    var model = BuildActiveModel() with { Origin = ContentOriginKind.CatalogoOffline };
    var cut = Render<BibleChallengeScreen>(parameters => parameters
      .Add(p => p.Model, model));

    Assert.Contains("Modo offline", cut.Markup, StringComparison.OrdinalIgnoreCase);
    Assert.True(cut.Find("[data-bible-action='complete-day']").HasAttribute("disabled"));
  }

  /// <summary>
  /// O modal de recálculo exibe a prévia de compressão normal e pede nova data final quando o prazo venceu.
  /// </summary>
  [Fact]
  public void ActiveScreen_modal_recalcular_cobre_compressao_e_prazo_vencido()
  {
    var confirmed = false;
    var normalModal = new BibleRecalculateModalModel(
      IsOpen: true,
      RequiresNewEndDate: false,
      EffectiveEndDateText: "31 de dezembro de 2026",
      RemainingChapters: 1000,
      RemainingDays: 250,
      AverageChaptersPerDay: 4.0,
      MaxChaptersInSingleDay: 5);

    var cutNormal = Render<BibleChallengeScreen>(parameters => parameters
      .Add(p => p.Model, BuildActiveModel() with { RecalculateModal = normalModal })
      .Add(p => p.OnConfirmRecalculate, () => confirmed = true));

    Assert.NotNull(cutNormal.Find("[data-bible-recalc-preview]"));
    Assert.Empty(cutNormal.FindAll("[data-bible-input='new-end-date']"));
    cutNormal.Find("[data-bible-action='confirm-recalculate']").Click();
    Assert.True(confirmed);

    var expiredModal = normalModal with
    {
      RequiresNewEndDate = true,
      SelectedNewEndDate = new DateOnly(2027, 2, 1)
    };

    var cutExpired = Render<BibleChallengeScreen>(parameters => parameters
      .Add(p => p.Model, BuildActiveModel() with { RecalculateModal = expiredModal }));

    Assert.NotNull(cutExpired.Find("[data-bible-input='new-end-date']"));
  }

  /// <summary>
  /// A sub-aba Dias do Plano exibe filtros e abre o dia selecionado; a aba Livros agrupa AT/NT e histórico.
  /// </summary>
  [Fact]
  public void ActiveScreen_sub_abas_dias_e_livros_funcionam_corretamente()
  {
    var openedDay = 0;
    var daysModel = BuildActiveModel() with
    {
      SelectedTab = BibleChallengeTabKind.Dias,
      ScheduleDays =
      [
        new BibleScheduleDayItemModel(1, "1 de janeiro de 2026", "Gn 1–3", 3, 3, 80, true, false),
        new BibleScheduleDayItemModel(2, "2 de janeiro de 2026", "Gn 4–6", 0, 3, 82, false, true)
      ]
    };

    var cutDays = Render<BibleChallengeScreen>(parameters => parameters
      .Add(p => p.Model, daysModel)
      .Add(p => p.OnOpenDay, d => openedDay = d));

    cutDays.Find("[data-bible-day-item='2']").Click();
    Assert.Equal(2, openedDay);

    var openedChapter = 0;
    var booksModel = BuildActiveModel() with
    {
      SelectedTab = BibleChallengeTabKind.Livros,
      Testaments =
      [
        new BibleTestamentProgressViewModel("OldTestament", "Antigo Testamento", 1, 46, 50, 1041, 4.8),
        new BibleTestamentProgressViewModel("NewTestament", "Novo Testamento", 0, 27, 0, 260, 0)
      ],
      Books =
      [
        new BibleBookProgressViewModel(1, "Gn", "Gênesis", "OldTestament", false, 50, 50, 100, true, 1),
        new BibleBookProgressViewModel(47, "Mt", "Mateus", "NewTestament", false, 0, 28, 0, false, 1042)
      ],
      CycleHistory =
      [
        new BibleCycleHistoryItemModel(Guid.NewGuid(), "Concluído", "1 de janeiro de 2025 — 31 de dezembro de 2025", 1301, 1301, 100)
      ]
    };

    var cutBooks = Render<BibleChallengeScreen>(parameters => parameters
      .Add(p => p.Model, booksModel)
      .Add(p => p.OnOpenChapter, idx => openedChapter = idx));

    Assert.NotNull(cutBooks.Find("[data-bible-books-group='OldTestament']"));
    Assert.NotNull(cutBooks.Find("[data-bible-books-group='NewTestament']"));
    Assert.NotNull(cutBooks.Find("[data-bible-history]"));

    cutBooks.Find("[data-bible-book='47']").Click();
    Assert.Equal(1042, openedChapter);
  }

  /// <summary>
  /// A tela de Liturgia renderiza o cartão de atalho sóbrio do Desafio da Bíblia e dispara navegação.
  /// </summary>
  [Fact]
  public void LiturgyScreen_exibe_cartao_desafio_biblia_e_dispara_callback()
  {
    var opened = false;
    var liturgyModel = new LiturgyScreenModel(
      "TERÇA-FEIRA · 29 DE DEZEMBRO",
      "5º Dia da Oitava do Natal",
      ContentOriginKind.AoVivo,
      Liturg.SharedKernel.LiturgicalColor.Branco,
      [new LiturgyTabModel("primeira", "1ª Leitura", true)],
      new ReadingBlockModel("1ª LEITURA", "1Jo 2,3-11", "Caríssimos...", UseCapitular: true),
      null,
      null,
      "Mistérios Dolorosos",
      true);

    var shortcut = new BibleChallengeShortcutModel(
      true, "DESAFIO DA BÍBLIA", "Dia 4 · Gn 10–12", "10/1.301 capítulos · 0,8% concluído", 0.8);

    var cut = Render<LiturgyScreen>(parameters => parameters
      .Add(p => p.Model, liturgyModel)
      .Add(p => p.BibleChallengeShortcut, shortcut)
      .Add(p => p.OnOpenBibleChallenge, () => opened = true));

    cut.Find("[data-liturgy-bible-shortcut]").Click();
    Assert.True(opened);
  }

  /// <summary>
  /// A tela de Conta exibe o atalho do Desafio da Bíblia na aba Informações e dispara navegação.
  /// </summary>
  [Fact]
  public void AccountScreen_exibe_atalho_desafio_biblia_na_aba_perfil()
  {
    var opened = false;
    var shortcut = new BibleChallengeShortcutModel(
      false, "DESAFIO DA BÍBLIA EM 1 ANO", "Leia os 73 livros em 365 dias", "Ordem canônica • Gratuito");

    var model = new AccountScreenModel(
      IsAuthenticated: true,
      DisplayName: "Maria",
      Email: "maria@liturg.app",
      SelectedTab: AccountTabKind.Perfil,
      BibleChallenge: shortcut);

    var cut = Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, model)
      .Add(p => p.OnOpenBibleChallenge, () => opened = true));

    cut.Find("[data-account-bible-shortcut]").Click();
    Assert.True(opened);
  }

  private static BibleChallengeScreenModel BuildActiveModel() =>
    new(
      CompletedChapters: 10,
      TotalChapters: 1301,
      CompletionPercentage: 0.8,
      CurrentStreakDays: 3,
      PaceStatus: BiblePaceStatusKind.EmDia,
      PaceStatusLabel: "Em dia",
      TargetEndDateText: "31 de dezembro de 2026",
      Origin: ContentOriginKind.AoVivo,
      SelectedTab: BibleChallengeTabKind.Hoje,
      TodayDayNumber: 1,
      ViewingDayNumber: 1,
      ViewingDayTitle: "Dia 1 · Gn 1",
      ViewingDayDateText: "1 de janeiro de 2026",
      IsViewingDayCompleted: false,
      IsLoadingReading: false,
      IsBusyAction: false,
      Chapters:
      [
        new BibleDayChapterViewModel(
          1, 1, "Gn", "Gênesis", 1, 2, "Bíblia Sagrada Católica", false,
          [
            new BibleVerseViewModel(1, "No princípio, Deus criou o céu e a terra."),
            new BibleVerseViewModel(2, "A terra estava sem forma e vazia.")
          ])
      ],
      StandaloneChapter: null,
      ScheduleFilter: BibleScheduleFilterKind.Todos,
      IsLoadingSchedule: false,
      ScheduleDays: [],
      Testaments: [],
      Books: [],
      CycleHistory: [],
      RecalculateModal: new BibleRecalculateModalModel(IsOpen: false));
}
