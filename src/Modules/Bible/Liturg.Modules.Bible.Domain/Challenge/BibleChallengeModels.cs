using Liturg.SharedKernel.Bible;

namespace Liturg.Modules.Bible.Domain;

/// <summary>
/// Projeção leve de metadados de um capítulo canônico (sem o texto dos versículos) para cálculos de progresso e cronograma.
/// </summary>
/// <param name="CanonicalIndex">Índice sequencial canônico global do capítulo (1 a 1.301).</param>
/// <param name="BookOrder">Ordem canônica do livro (1 a 73).</param>
/// <param name="BookAbbreviation">Abreviação canônica CNBB do livro.</param>
/// <param name="BookName">Nome oficial em Português do Brasil do livro.</param>
/// <param name="Testament">Testamento ao qual o livro pertence.</param>
/// <param name="ChapterNumber">Número do capítulo dentro do livro.</param>
/// <param name="VerseCount">Quantidade total de versículos do capítulo.</param>
public sealed record BibleChapterCatalogEntry(
  int CanonicalIndex,
  int BookOrder,
  string BookAbbreviation,
  string BookName,
  Testament Testament,
  int ChapterNumber,
  int VerseCount);

/// <summary>
/// Progresso consolidado de leitura de um livro canônico dentro de um ciclo do desafio.
/// </summary>
/// <param name="BookOrder">Ordem canônica do livro (1 a 73).</param>
/// <param name="BookAbbreviation">Abreviação canônica CNBB.</param>
/// <param name="BookName">Nome oficial em Português do Brasil.</param>
/// <param name="Testament">Testamento ao qual o livro pertence.</param>
/// <param name="IsDeuterocanonical">Indica se o livro pertence ao conjunto deuterocanônico.</param>
/// <param name="CompletedChapters">Quantidade de capítulos concluídos neste livro.</param>
/// <param name="TotalChapters">Quantidade total de capítulos deste livro.</param>
/// <param name="CompletionPercentage">Percentual concluído do livro (0 a 100).</param>
/// <param name="IsCompleted">Indica se todos os capítulos do livro foram concluídos.</param>
public sealed record BibleBookProgress(
  int BookOrder,
  string BookAbbreviation,
  string BookName,
  Testament Testament,
  bool IsDeuterocanonical,
  int CompletedChapters,
  int TotalChapters,
  double CompletionPercentage,
  bool IsCompleted);

/// <summary>
/// Progresso consolidado de leitura por Testamento (Antigo: 46 livros; Novo: 27 livros).
/// </summary>
/// <param name="Testament">Testamento bíblico avaliado.</param>
/// <param name="Label">Rótulo em Português do Brasil do testamento.</param>
/// <param name="CompletedBooks">Quantidade de livros integralmente concluídos no testamento.</param>
/// <param name="TotalBooks">Quantidade total de livros do testamento.</param>
/// <param name="CompletedChapters">Quantidade de capítulos concluídos no testamento.</param>
/// <param name="TotalChapters">Quantidade total de capítulos do testamento.</param>
/// <param name="CompletionPercentage">Percentual concluído de capítulos no testamento (0 a 100).</param>
public sealed record BibleTestamentProgress(
  Testament Testament,
  string Label,
  int CompletedBooks,
  int TotalBooks,
  int CompletedChapters,
  int TotalChapters,
  double CompletionPercentage);

/// <summary>
/// Métricas derivadas de progresso, ritmo e sequência de um <see cref="BibleChallengeCycle"/>.
/// </summary>
/// <param name="CompletedChapters">Quantidade total de capítulos concluídos no ciclo.</param>
/// <param name="TotalChapters">Quantidade total de capítulos do plano canônico (1.301).</param>
/// <param name="RemainingChapters">Quantidade de capítulos ainda pendentes.</param>
/// <param name="CompletionPercentage">Percentual geral concluído (0 a 100).</param>
/// <param name="CompletedDays">Quantidade de dias do cronograma atual com todos os capítulos concluídos.</param>
/// <param name="TotalScheduledDays">Quantidade total de dias no cronograma atual.</param>
/// <param name="PaceStatus">Classificação de ritmo em relação à data de referência.</param>
/// <param name="DaysBehind">Quantidade de dias em atraso (0 quando não atrasado nem vencido).</param>
/// <param name="DaysAhead">Quantidade de dias futuros concluídos antecipadamente (0 quando não adiantado).</param>
/// <param name="CurrentStreakDays">Sequência atual de dias consecutivos com ao menos 1 capítulo concluído.</param>
/// <param name="LongestStreakDays">Maior sequência histórica de dias consecutivos com leitura no ciclo.</param>
/// <param name="CurrentDayNumber">Número do dia recomendado para leitura na data de referência.</param>
/// <param name="OldTestament">Progresso consolidado do Antigo Testamento.</param>
/// <param name="NewTestament">Progresso consolidado do Novo Testamento.</param>
/// <param name="Books">Progresso detalhado de cada um dos 73 livros em ordem canônica.</param>
public sealed record BibleChallengeMetrics(
  int CompletedChapters,
  int TotalChapters,
  int RemainingChapters,
  double CompletionPercentage,
  int CompletedDays,
  int TotalScheduledDays,
  BibleChallengePaceStatus PaceStatus,
  int DaysBehind,
  int DaysAhead,
  int CurrentStreakDays,
  int LongestStreakDays,
  int? CurrentDayNumber,
  BibleTestamentProgress OldTestament,
  BibleTestamentProgress NewTestament,
  IReadOnlyList<BibleBookProgress> Books);

/// <summary>
/// Projeção resumida de um ciclo do Desafio da Bíblia para listagem de histórico da conta.
/// </summary>
/// <param name="Id">Identificador único do ciclo.</param>
/// <param name="Status">Status atual do ciclo (<c>Active</c>, <c>Completed</c> ou <c>Archived</c>).</param>
/// <param name="StartDate">Data de início configurada para o ciclo.</param>
/// <param name="TargetEndDate">Data final prevista do ciclo.</param>
/// <param name="CurrentScheduleVersion">Versão atual do cronograma do ciclo.</param>
/// <param name="CompletedChapters">Quantidade de capítulos concluídos no ciclo.</param>
/// <param name="TotalChapters">Quantidade total de capítulos esperados (1.301).</param>
/// <param name="RecalculationCount">Quantidade de recálculos de ritmo aplicados no ciclo.</param>
/// <param name="StartedAtUtc">Instante UTC de início do ciclo.</param>
/// <param name="CompletedAtUtc">Instante UTC de conclusão do ciclo, quando concluído.</param>
/// <param name="ArchivedAtUtc">Instante UTC de arquivamento do ciclo, quando arquivado.</param>
public sealed record BibleChallengeCycleSummary(
  Guid Id,
  BibleChallengeStatus Status,
  DateOnly StartDate,
  DateOnly TargetEndDate,
  int CurrentScheduleVersion,
  int CompletedChapters,
  int TotalChapters,
  int RecalculationCount,
  DateTimeOffset StartedAtUtc,
  DateTimeOffset? CompletedAtUtc,
  DateTimeOffset? ArchivedAtUtc);

/// <summary>
/// Resultado detalhado da marcação ou desmarcação de conclusão de um capítulo individual no ciclo.
/// </summary>
/// <param name="CanonicalChapterIndex">Índice canônico global do capítulo alterado (1 a 1.301).</param>
/// <param name="IsCompleted">Estado final de conclusão do capítulo após a operação.</param>
/// <param name="WasAlreadyInRequestedState">Indica que o capítulo já se encontrava no estado solicitado (idempotência).</param>
/// <param name="AffectedDayNumber">Número do dia do cronograma atual que contém o capítulo, se existir.</param>
/// <param name="AffectedDayCompletedNow">Indica se o dia afetado passou a ficar 100% concluído exatamente nesta operação.</param>
/// <param name="AffectedDayIsCompleted">Indica se todos os capítulos do dia afetado estão concluídos após a operação.</param>
/// <param name="CycleCompletedNow">Indica se o ciclo atingiu os 1.301 capítulos e foi concluído nesta operação.</param>
/// <param name="CycleStatus">Status final do ciclo após a operação.</param>
public sealed record ChapterCompletionMutationResult(
  int CanonicalChapterIndex,
  bool IsCompleted,
  bool WasAlreadyInRequestedState,
  int? AffectedDayNumber,
  bool AffectedDayCompletedNow,
  bool AffectedDayIsCompleted,
  bool CycleCompletedNow,
  BibleChallengeStatus CycleStatus);

/// <summary>
/// Resultado detalhado da conclusão em lote de todos os capítulos pendentes de um dia do cronograma.
/// </summary>
/// <param name="DayNumber">Número do dia concluído no cronograma atual.</param>
/// <param name="NewlyCompletedChapterIndices">Índices canônicos efetivamente marcados nesta operação (vazio se já estava concluído).</param>
/// <param name="DayCompletedNow">Indica se o dia passou de incompleto para 100% concluído nesta operação.</param>
/// <param name="CycleCompletedNow">Indica se o ciclo atingiu os 1.301 capítulos e foi concluído nesta operação.</param>
/// <param name="CycleStatus">Status final do ciclo após a operação.</param>
public sealed record DayCompletionMutationResult(
  int DayNumber,
  IReadOnlyList<int> NewlyCompletedChapterIndices,
  bool DayCompletedNow,
  bool CycleCompletedNow,
  BibleChallengeStatus CycleStatus);

/// <summary>
/// Prévia ou resultado aplicado do recálculo de ritmo por compressão do desafio bíblico (ADR-0053).
/// </summary>
/// <param name="ReferenceDate">Data de referência utilizada como início da redistribuição dos capítulos pendentes.</param>
/// <param name="EffectiveTargetEndDate">Data final efetiva considerada na compressão.</param>
/// <param name="RemainingChapters">Quantidade de capítulos ainda não concluídos redistribuídos em ordem canônica.</param>
/// <param name="RemainingDays">Quantidade de dias efetivos alocados para os capítulos restantes.</param>
/// <param name="AverageChaptersPerDay">Nova média de capítulos por dia nos dias pendentes.</param>
/// <param name="AverageVersesPerDay">Nova média de versículos por dia nos dias pendentes.</param>
/// <param name="PreservedCompletedDaysCount">Quantidade de dias já concluídos preservados no histórico do cronograma.</param>
/// <param name="NewPendingDaysCount">Quantidade de novos dias gerados para os capítulos restantes.</param>
/// <param name="TargetEndDateChanged">Indica se a data final do ciclo foi alterada em relação à anterior.</param>
/// <param name="ProposedSchedule">Cronograma completo resultante (dias concluídos preservados + novos dias pendentes).</param>
public sealed record BibleChallengeRecalculationPreview(
  DateOnly ReferenceDate,
  DateOnly EffectiveTargetEndDate,
  int RemainingChapters,
  int RemainingDays,
  double AverageChaptersPerDay,
  double AverageVersesPerDay,
  int PreservedCompletedDaysCount,
  int NewPendingDaysCount,
  bool TargetEndDateChanged,
  IReadOnlyList<BibleChallengeScheduleDay> ProposedSchedule);

/// <summary>
/// Resumo acumulado entre todos os ciclos (ativos, concluídos e arquivados) de um usuário para avaliação de conquistas.
/// </summary>
/// <param name="TotalCompletedDays">Total acumulado de dias 100% concluídos em todos os ciclos da conta.</param>
/// <param name="LongestStreakDays">Maior sequência consecutiva de dias com leitura alcançada em qualquer ciclo.</param>
/// <param name="PentateuchCompletedBooks">Quantidade de livros do Pentateuco (ordens 1 a 5) concluídos em ao menos um ciclo.</param>
/// <param name="GospelsCompletedBooks">Quantidade de Evangelhos (ordens 47 a 50) concluídos em ao menos um ciclo.</param>
/// <param name="OldTestamentCompletedBooks">Quantidade de livros do Antigo Testamento (máx. 46) concluídos em ao menos um ciclo.</param>
/// <param name="NewTestamentCompletedBooks">Quantidade de livros do Novo Testamento (máx. 27) concluídos em ao menos um ciclo.</param>
/// <param name="CompletedCyclesCount">Total de ciclos integralmente concluídos (1.301 capítulos).</param>
public sealed record BibleChallengeAllTimeAchievements(
  int TotalCompletedDays,
  int LongestStreakDays,
  int PentateuchCompletedBooks,
  int GospelsCompletedBooks,
  int OldTestamentCompletedBooks,
  int NewTestamentCompletedBooks,
  int CompletedCyclesCount)
{
  /// <summary>
  /// Instância vazia utilizada quando o usuário ainda não possui ciclos registrados.
  /// </summary>
  public static BibleChallengeAllTimeAchievements Empty { get; } = new(0, 0, 0, 0, 0, 0, 0);
}
