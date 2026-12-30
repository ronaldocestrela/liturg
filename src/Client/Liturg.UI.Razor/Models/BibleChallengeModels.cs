namespace Liturg.UI.Razor.Models;

/// <summary>
/// Sub-abas internas da tela ativa do Desafio da Bíblia em 1 Ano (<c>/biblia</c>).
/// </summary>
public enum BibleChallengeTabKind
{
  /// <summary>
  /// Leitura do dia atual ou do dia/capítulo selecionado.
  /// </summary>
  Hoje,

  /// <summary>
  /// Navegador dos dias do plano atual.
  /// </summary>
  Dias,

  /// <summary>
  /// Visão dos 73 livros agrupados por Testamento, histórico de ciclos e reinício.
  /// </summary>
  Livros
}

/// <summary>
/// Filtro de status aplicado na sub-aba <i>Dias do Plano</i>.
/// </summary>
public enum BibleScheduleFilterKind
{
  /// <summary>
  /// Exibe todos os dias do cronograma.
  /// </summary>
  Todos,

  /// <summary>
  /// Exibe apenas os dias ainda não concluídos.
  /// </summary>
  Pendentes,

  /// <summary>
  /// Exibe apenas os dias 100% concluídos.
  /// </summary>
  Concluidos
}

/// <summary>
/// Status de ritmo do ciclo ativo do Desafio da Bíblia.
/// </summary>
public enum BiblePaceStatusKind
{
  /// <summary>
  /// Usuário está em dia com o cronograma.
  /// </summary>
  EmDia,

  /// <summary>
  /// Usuário concluiu dias futuros antecipadamente.
  /// </summary>
  Adiantado,

  /// <summary>
  /// Usuário possui dias anteriores pendentes dentro do prazo original.
  /// </summary>
  Atrasado,

  /// <summary>
  /// O prazo final original foi ultrapassado com capítulos pendentes.
  /// </summary>
  PrazoVencido
}

/// <summary>
/// Modelo enxuto para o cartão de atalho do Desafio da Bíblia nas telas de Liturgia e Conta.
/// </summary>
/// <param name="HasActiveChallenge">Indica se o usuário possui um ciclo ativo.</param>
/// <param name="Kicker">Sobretítulo curto em caixa alta.</param>
/// <param name="Title">Título principal exibido no cartão.</param>
/// <param name="Subtitle">Subtítulo com progresso ou convite discreto.</param>
/// <param name="CompletionPercentage">Percentual concluído opcional (0 a 100) para barra discreta.</param>
public sealed record BibleChallengeShortcutModel(
  bool HasActiveChallenge,
  string Kicker,
  string Title,
  string Subtitle,
  double? CompletionPercentage = null);

/// <summary>
/// Modelo da tela de configuração inicial para usuário autenticado sem ciclo ativo.
/// </summary>
/// <param name="SelectedStartDate">Data de início selecionada.</param>
/// <param name="EstimatedEndDateText">Data prevista de término (<c>+364 dias</c>) já formatada em PT-BR.</param>
/// <param name="PreviousCyclesCount">Total de ciclos encerrados anteriormente.</param>
/// <param name="CompletedCyclesCount">Total de ciclos concluídos integralmente.</param>
/// <param name="IsBusy">Indica se a criação do ciclo está em andamento.</param>
/// <param name="ErrorMessage">Mensagem amigável de erro, se houver.</param>
public sealed record BibleChallengeSetupModel(
  DateOnly SelectedStartDate,
  string EstimatedEndDateText,
  int PreviousCyclesCount = 0,
  int CompletedCyclesCount = 0,
  bool IsBusy = false,
  string? ErrorMessage = null);

/// <summary>
/// Versículo bíblico para renderização na leitura integrada.
/// </summary>
/// <param name="Number">Número do versículo.</param>
/// <param name="Text">Texto integral do versículo.</param>
public sealed record BibleVerseViewModel(int Number, string Text);

/// <summary>
/// Capítulo bíblico completo exibido na sub-aba de leitura.
/// </summary>
/// <param name="CanonicalIndex">Índice canônico global (1 a 1.301).</param>
/// <param name="BookOrder">Ordem canônica do livro (1 a 73).</param>
/// <param name="BookAbbreviation">Abreviação CNBB do livro.</param>
/// <param name="BookName">Nome oficial em Português do Brasil do livro.</param>
/// <param name="ChapterNumber">Número do capítulo dentro do livro.</param>
/// <param name="VerseCount">Total de versículos.</param>
/// <param name="TranslationName">Nome da tradução bíblica.</param>
/// <param name="IsCompleted">Indica se o capítulo foi concluído no ciclo ativo.</param>
/// <param name="Verses">Versículos do capítulo em ordem crescente.</param>
public sealed record BibleDayChapterViewModel(
  int CanonicalIndex,
  int BookOrder,
  string BookAbbreviation,
  string BookName,
  int ChapterNumber,
  int VerseCount,
  string TranslationName,
  bool IsCompleted,
  IReadOnlyList<BibleVerseViewModel> Verses);

/// <summary>
/// Item de dia exibido no navegador da sub-aba <i>Dias do Plano</i>.
/// </summary>
/// <param name="DayNumber">Número sequencial do dia no plano.</param>
/// <param name="ScheduledDateText">Data prevista formatada em PT-BR (sem <c>CultureInfo</c>).</param>
/// <param name="ChapterRangeText">Faixa resumida de capítulos (ex.: <c>Gn 1–3</c>).</param>
/// <param name="CompletedChapters">Capítulos já concluídos neste dia.</param>
/// <param name="TotalChapters">Total de capítulos do dia.</param>
/// <param name="TotalVerses">Soma de versículos do dia.</param>
/// <param name="IsCompleted">Indica se 100% do dia foi concluído.</param>
/// <param name="IsToday">Indica se corresponde ao dia recomendado para hoje.</param>
public sealed record BibleScheduleDayItemModel(
  int DayNumber,
  string ScheduledDateText,
  string ChapterRangeText,
  int CompletedChapters,
  int TotalChapters,
  int TotalVerses,
  bool IsCompleted,
  bool IsToday);

/// <summary>
/// Progresso consolidado de um Testamento (Antigo ou Novo).
/// </summary>
/// <param name="TestamentCode">Código (<c>OldTestament</c> ou <c>NewTestament</c>).</param>
/// <param name="Label">Rótulo em Português do Brasil.</param>
/// <param name="CompletedBooks">Livros concluídos.</param>
/// <param name="TotalBooks">Total de livros.</param>
/// <param name="CompletedChapters">Capítulos concluídos.</param>
/// <param name="TotalChapters">Total de capítulos.</param>
/// <param name="CompletionPercentage">Percentual concluído (0 a 100).</param>
public sealed record BibleTestamentProgressViewModel(
  string TestamentCode,
  string Label,
  int CompletedBooks,
  int TotalBooks,
  int CompletedChapters,
  int TotalChapters,
  double CompletionPercentage);

/// <summary>
/// Progresso de um dos 73 livros canônicos na sub-aba <i>Livros</i>.
/// </summary>
/// <param name="BookOrder">Ordem canônica do livro (1 a 73).</param>
/// <param name="Abbreviation">Abreviação CNBB.</param>
/// <param name="CanonicalName">Nome oficial em Português do Brasil.</param>
/// <param name="TestamentCode">Código do Testamento.</param>
/// <param name="IsDeuterocanonical">Indica se o livro é deuterocanônico.</param>
/// <param name="CompletedChapters">Capítulos concluídos.</param>
/// <param name="TotalChapters">Total de capítulos.</param>
/// <param name="CompletionPercentage">Percentual concluído (0 a 100).</param>
/// <param name="IsCompleted">Indica se o livro foi concluído integralmente.</param>
/// <param name="FirstCanonicalIndex">Índice canônico do capítulo 1 deste livro para abertura rápida.</param>
public sealed record BibleBookProgressViewModel(
  int BookOrder,
  string Abbreviation,
  string CanonicalName,
  string TestamentCode,
  bool IsDeuterocanonical,
  int CompletedChapters,
  int TotalChapters,
  double CompletionPercentage,
  bool IsCompleted,
  int FirstCanonicalIndex);

/// <summary>
/// Item do histórico de ciclos anteriores exibido na aba <i>Livros</i>.
/// </summary>
/// <param name="CycleId">Identificador do ciclo.</param>
/// <param name="StatusLabel">Rótulo amigável do status (<c>Concluído</c> ou <c>Arquivado</c>).</param>
/// <param name="PeriodText">Período formatado em PT-BR.</param>
/// <param name="CompletedChapters">Capítulos concluídos no ciclo.</param>
/// <param name="TotalChapters">Total de capítulos (1.301).</param>
/// <param name="CompletionPercentage">Percentual atingido.</param>
public sealed record BibleCycleHistoryItemModel(
  Guid CycleId,
  string StatusLabel,
  string PeriodText,
  int CompletedChapters,
  int TotalChapters,
  double CompletionPercentage);

/// <summary>
/// Estado do modal de recálculo de ritmo por compressão ou extensão de prazo vencido.
/// </summary>
/// <param name="IsOpen">Indica se o modal está visível.</param>
/// <param name="IsLoading">Indica se a prévia ou aplicação está em andamento.</param>
/// <param name="RequiresNewEndDate">Indica que o prazo original venceu e exige nova data final.</param>
/// <param name="SelectedNewEndDate">Nova data final escolhida pelo usuário quando o prazo venceu.</param>
/// <param name="EffectiveEndDateText">Data final efetiva da prévia formatada em PT-BR.</param>
/// <param name="RemainingChapters">Capítulos pendentes redistribuídos.</param>
/// <param name="RemainingDays">Dias restantes alocados.</param>
/// <param name="AverageChaptersPerDay">Média de capítulos por dia na prévia.</param>
/// <param name="MaxChaptersInSingleDay">Máximo de capítulos em um único dia na prévia.</param>
/// <param name="ErrorMessage">Mensagem de erro amigável, quando houver.</param>
public sealed record BibleRecalculateModalModel(
  bool IsOpen,
  bool IsLoading = false,
  bool RequiresNewEndDate = false,
  DateOnly? SelectedNewEndDate = null,
  string? EffectiveEndDateText = null,
  int RemainingChapters = 0,
  int RemainingDays = 0,
  double AverageChaptersPerDay = 0,
  int MaxChaptersInSingleDay = 0,
  string? ErrorMessage = null);

/// <summary>
/// Modelo completo da tela ativa do Desafio da Bíblia em 1 Ano (<see cref="Screens.BibleChallengeScreen"/>).
/// </summary>
public sealed record BibleChallengeScreenModel(
  int CompletedChapters,
  int TotalChapters,
  double CompletionPercentage,
  int CurrentStreakDays,
  BiblePaceStatusKind PaceStatus,
  string PaceStatusLabel,
  string TargetEndDateText,
  ContentOriginKind Origin,
  BibleChallengeTabKind SelectedTab,
  int? TodayDayNumber,
  int? ViewingDayNumber,
  string? ViewingDayTitle,
  string? ViewingDayDateText,
  bool IsViewingDayCompleted,
  bool IsLoadingReading,
  bool IsBusyAction,
  IReadOnlyList<BibleDayChapterViewModel> Chapters,
  BibleDayChapterViewModel? StandaloneChapter,
  BibleScheduleFilterKind ScheduleFilter,
  bool IsLoadingSchedule,
  IReadOnlyList<BibleScheduleDayItemModel> ScheduleDays,
  IReadOnlyList<BibleTestamentProgressViewModel> Testaments,
  IReadOnlyList<BibleBookProgressViewModel> Books,
  IReadOnlyList<BibleCycleHistoryItemModel> CycleHistory,
  BibleRecalculateModalModel RecalculateModal,
  bool IsRestartModalOpen = false,
  DateOnly? RestartStartDate = null,
  string? StatusNotice = null,
  string? ErrorMessage = null);
