namespace Liturg.Client.Shared.ApiContracts;

/// <summary>
/// Corpo opcional da requisição para iniciar um novo ciclo do Desafio da Bíblia em 1 Ano.
/// </summary>
/// <param name="StartDate">Data de início desejada pelo usuário (padrão: data local atual).</param>
/// <param name="ReferenceDate">Data local de referência do cliente para cálculo de ritmo.</param>
public sealed record StartBibleChallengeRequestJson(
  DateOnly? StartDate = null,
  DateOnly? ReferenceDate = null);

/// <summary>
/// Corpo opcional da requisição para reiniciar o desafio arquivando o ciclo ativo anterior.
/// </summary>
/// <param name="StartDate">Data de início do novo ciclo (padrão: data local atual).</param>
/// <param name="ReferenceDate">Data local de referência do cliente.</param>
public sealed record RestartBibleChallengeRequestJson(
  DateOnly? StartDate = null,
  DateOnly? ReferenceDate = null);

/// <summary>
/// Corpo da requisição para marcar ou desmarcar a conclusão de um capítulo individual.
/// </summary>
/// <param name="IsCompleted"><c>true</c> para marcar como concluído; <c>false</c> para desmarcar.</param>
/// <param name="CompletedOnDate">Data local da leitura.</param>
public sealed record SetChapterCompletionRequestJson(
  bool IsCompleted,
  DateOnly? CompletedOnDate = null);

/// <summary>
/// Corpo opcional da requisição para concluir em lote todos os capítulos pendentes de um dia do cronograma.
/// </summary>
/// <param name="CompletedOnDate">Data local da conclusão.</param>
public sealed record CompleteChallengeDayRequestJson(
  DateOnly? CompletedOnDate = null);

/// <summary>
/// Corpo opcional da requisição para pré-visualizar ou aplicar o recálculo de ritmo por compressão.
/// </summary>
/// <param name="NewTargetEndDate">Nova data final opcional (obrigatória quando o prazo original já venceu).</param>
/// <param name="ReferenceDate">Data local de referência do cliente.</param>
/// <param name="PreviewOnly">Quando <c>true</c>, retorna apenas a prévia sem persistir alterações.</param>
public sealed record RecalculateBibleChallengePaceRequestJson(
  DateOnly? NewTargetEndDate = null,
  DateOnly? ReferenceDate = null,
  bool PreviewOnly = false);

/// <summary>
/// Versículo individual retornado pela API do módulo <c>Bible</c>.
/// </summary>
/// <param name="Number">Número do versículo dentro do capítulo.</param>
/// <param name="Text">Texto integral do versículo.</param>
public sealed record BibleVerseJson(int Number, string Text);

/// <summary>
/// Metadados canônicos e versículos integrais de um capítulo bíblico.
/// </summary>
/// <param name="CanonicalIndex">Índice sequencial canônico global do capítulo (1 a 1.301).</param>
/// <param name="BookOrder">Ordem canônica do livro no cânon católico (1 a 73).</param>
/// <param name="BookAbbreviation">Abreviação canônica CNBB do livro.</param>
/// <param name="BookName">Nome oficial em Português do Brasil do livro.</param>
/// <param name="ChapterNumber">Número do capítulo dentro do livro.</param>
/// <param name="VerseCount">Quantidade total de versículos do capítulo.</param>
/// <param name="CorpusVersion">Versão do corpus bíblico ingerido.</param>
/// <param name="TranslationName">Nome oficial da tradução bíblica.</param>
/// <param name="ContentHash">Hash SHA-256 determinístico usado como <c>ETag</c>.</param>
/// <param name="Verses">Versículos do capítulo em ordem crescente.</param>
public sealed record BibleChapterTextJson(
  int CanonicalIndex,
  int BookOrder,
  string BookAbbreviation,
  string BookName,
  int ChapterNumber,
  int VerseCount,
  string CorpusVersion,
  string TranslationName,
  string ContentHash,
  IReadOnlyList<BibleVerseJson> Verses);

/// <summary>
/// Resumo de um ciclo do Desafio da Bíblia retornado pela API.
/// </summary>
/// <param name="Id">Identificador único do ciclo.</param>
/// <param name="Status">Status do ciclo (<c>Active</c>, <c>Completed</c> ou <c>Archived</c>).</param>
/// <param name="StartDate">Data de início configurada.</param>
/// <param name="TargetEndDate">Data final prevista.</param>
/// <param name="CurrentScheduleVersion">Versão atual do cronograma.</param>
/// <param name="RecalculationCount">Quantidade de recálculos aplicados.</param>
/// <param name="CompletedChapters">Capítulos concluídos no ciclo.</param>
/// <param name="TotalChapters">Total de capítulos do plano (1.301).</param>
/// <param name="CompletionPercentage">Percentual concluído (0 a 100).</param>
/// <param name="StartedAtUtc">Instante UTC de início.</param>
/// <param name="CompletedAtUtc">Instante UTC de conclusão, quando aplicável.</param>
/// <param name="ArchivedAtUtc">Instante UTC de arquivamento, quando aplicável.</param>
public sealed record BibleChallengeCycleSummaryJson(
  Guid Id,
  string Status,
  DateOnly StartDate,
  DateOnly TargetEndDate,
  int CurrentScheduleVersion,
  int RecalculationCount,
  int CompletedChapters,
  int TotalChapters,
  double CompletionPercentage,
  DateTimeOffset StartedAtUtc,
  DateTimeOffset? CompletedAtUtc,
  DateTimeOffset? ArchivedAtUtc);

/// <summary>
/// Referência leve de capítulo atribuído a um dia do cronograma.
/// </summary>
/// <param name="CanonicalIndex">Índice canônico global do capítulo (1 a 1.301).</param>
/// <param name="BookOrder">Ordem canônica do livro (1 a 73).</param>
/// <param name="BookAbbreviation">Abreviação canônica CNBB do livro.</param>
/// <param name="BookName">Nome oficial em Português do Brasil do livro.</param>
/// <param name="ChapterNumber">Número do capítulo dentro do livro.</param>
/// <param name="VerseCount">Total de versículos do capítulo.</param>
/// <param name="IsCompleted">Indica se o capítulo foi concluído.</param>
/// <param name="CompletedOnDate">Data local da conclusão, quando aplicável.</param>
public sealed record BibleChallengeDayChapterRefJson(
  int CanonicalIndex,
  int BookOrder,
  string BookAbbreviation,
  string BookName,
  int ChapterNumber,
  int VerseCount,
  bool IsCompleted,
  DateOnly? CompletedOnDate);

/// <summary>
/// Resumo de um dia do cronograma com o estado de conclusão dos seus capítulos.
/// </summary>
/// <param name="DayNumber">Número sequencial do dia no cronograma.</param>
/// <param name="ScheduledDate">Data prevista para a leitura.</param>
/// <param name="TotalVerses">Soma de versículos do dia.</param>
/// <param name="CompletedChapters">Capítulos já concluídos neste dia.</param>
/// <param name="TotalChapters">Total de capítulos atribuídos ao dia.</param>
/// <param name="IsCompleted">Indica se 100% do dia está concluído.</param>
/// <param name="Chapters">Capítulos atribuídos ao dia em ordem canônica.</param>
public sealed record BibleChallengeScheduleDayJson(
  int DayNumber,
  DateOnly ScheduledDate,
  int TotalVerses,
  int CompletedChapters,
  int TotalChapters,
  bool IsCompleted,
  IReadOnlyList<BibleChallengeDayChapterRefJson> Chapters);

/// <summary>
/// Progresso de um livro canônico da Bíblia Católica no ciclo ativo.
/// </summary>
/// <param name="BookOrder">Ordem canônica do livro (1 a 73).</param>
/// <param name="Abbreviation">Abreviação canônica CNBB.</param>
/// <param name="CanonicalName">Nome oficial em Português do Brasil.</param>
/// <param name="Testament">Código do testamento (<c>OldTestament</c> ou <c>NewTestament</c>).</param>
/// <param name="IsDeuterocanonical">Indica se o livro é deuterocanônico.</param>
/// <param name="CompletedChapters">Capítulos concluídos no livro.</param>
/// <param name="TotalChapters">Total de capítulos do livro.</param>
/// <param name="CompletionPercentage">Percentual concluído do livro (0 a 100).</param>
/// <param name="IsCompleted">Indica se o livro foi integralmente concluído.</param>
public sealed record BibleBookProgressJson(
  int BookOrder,
  string Abbreviation,
  string CanonicalName,
  string Testament,
  bool IsDeuterocanonical,
  int CompletedChapters,
  int TotalChapters,
  double CompletionPercentage,
  bool IsCompleted);

/// <summary>
/// Progresso consolidado por Testamento (Antigo: 46 livros; Novo: 27 livros).
/// </summary>
/// <param name="Testament">Código do testamento.</param>
/// <param name="Label">Rótulo em Português do Brasil.</param>
/// <param name="CompletedBooks">Livros concluídos no testamento.</param>
/// <param name="TotalBooks">Total de livros no testamento.</param>
/// <param name="CompletedChapters">Capítulos concluídos no testamento.</param>
/// <param name="TotalChapters">Total de capítulos no testamento.</param>
/// <param name="CompletionPercentage">Percentual concluído no testamento (0 a 100).</param>
public sealed record BibleTestamentProgressJson(
  string Testament,
  string Label,
  int CompletedBooks,
  int TotalBooks,
  int CompletedChapters,
  int TotalChapters,
  double CompletionPercentage);

/// <summary>
/// Indicadores de ritmo e sequência do ciclo ativo.
/// </summary>
/// <param name="Status">Status de ritmo (<c>EmDia</c>, <c>Adiantado</c>, <c>Atrasado</c> ou <c>PrazoVencido</c>).</param>
/// <param name="DaysBehind">Dias em atraso.</param>
/// <param name="DaysAhead">Dias futuros concluídos antecipadamente.</param>
/// <param name="CompletedDays">Dias concluídos no cronograma atual.</param>
/// <param name="TotalScheduledDays">Total de dias no cronograma atual.</param>
/// <param name="CurrentStreakDays">Sequência atual de dias consecutivos com leitura.</param>
/// <param name="LongestStreakDays">Maior sequência de dias consecutivos no ciclo.</param>
/// <param name="IsDeadlineExpired">Indica se o prazo final foi ultrapassado com capítulos pendentes.</param>
public sealed record BibleChallengePaceJson(
  string Status,
  int DaysBehind,
  int DaysAhead,
  int CompletedDays,
  int TotalScheduledDays,
  int CurrentStreakDays,
  int LongestStreakDays,
  bool IsDeadlineExpired);

/// <summary>
/// Resumo acumulado (<i>all-time</i>) de conquistas do Desafio da Bíblia retornado por <c>GET /api/v1/biblia/desafio</c>.
/// </summary>
/// <param name="TotalCompletedDays">Total acumulado de dias 100% concluídos em todos os ciclos.</param>
/// <param name="LongestStreakDays">Maior sequência consecutiva de dias com leitura em qualquer ciclo.</param>
/// <param name="PentateuchCompletedBooks">Livros do Pentateuco (1 a 5) concluídos em ao menos um ciclo.</param>
/// <param name="GospelsCompletedBooks">Evangelhos (47 a 50) concluídos em ao menos um ciclo.</param>
/// <param name="OldTestamentCompletedBooks">Livros do Antigo Testamento concluídos em ao menos um ciclo.</param>
/// <param name="NewTestamentCompletedBooks">Livros do Novo Testamento concluídos em ao menos um ciclo.</param>
/// <param name="CompletedCyclesCount">Total de ciclos integralmente concluídos (1.301 capítulos).</param>
public sealed record BibleChallengeAchievementsSummaryJson(
  int TotalCompletedDays,
  int LongestStreakDays,
  int PentateuchCompletedBooks,
  int GospelsCompletedBooks,
  int OldTestamentCompletedBooks,
  int NewTestamentCompletedBooks,
  int CompletedCyclesCount);

/// <summary>
/// Projeção leve da resposta de <c>GET /api/v1/biblia/desafio</c> usada para sincronizar conquistas em <c>/conta</c>.
/// </summary>
/// <param name="HasActiveChallenge">Indica se existe um ciclo ativo em andamento.</param>
/// <param name="PreviousCyclesCount">Quantidade de ciclos encerrados (concluídos ou arquivados).</param>
/// <param name="CompletedCyclesCount">Quantidade de ciclos integralmente concluídos.</param>
/// <param name="AchievementsSummary">Resumo acumulado de conquistas entre todos os ciclos da conta.</param>
public sealed record ActiveBibleChallengeOverviewJson(
  bool HasActiveChallenge,
  int PreviousCyclesCount,
  int CompletedCyclesCount,
  BibleChallengeAchievementsSummaryJson? AchievementsSummary);

/// <summary>
/// Visão consolidada completa do Desafio da Bíblia em 1 Ano retornada por <c>GET /api/v1/biblia/desafio</c>.
/// </summary>
/// <param name="HasActiveChallenge">Indica se existe um ciclo ativo.</param>
/// <param name="ActiveCycle">Resumo do ciclo ativo, quando existir.</param>
/// <param name="Pace">Indicadores de ritmo e sequência, quando existir ciclo ativo.</param>
/// <param name="TodayReading">Leitura recomendada para hoje, quando existir ciclo ativo.</param>
/// <param name="TestamentProgress">Progresso por Testamento.</param>
/// <param name="BookProgress">Progresso dos 73 livros canônicos.</param>
/// <param name="PreviousCyclesCount">Total de ciclos encerrados (concluídos ou arquivados).</param>
/// <param name="CompletedCyclesCount">Total de ciclos concluídos integralmente.</param>
/// <param name="AchievementsSummary">Resumo acumulado entre todos os ciclos da conta.</param>
public sealed record ActiveBibleChallengeJson(
  bool HasActiveChallenge,
  BibleChallengeCycleSummaryJson? ActiveCycle,
  BibleChallengePaceJson? Pace,
  BibleChallengeScheduleDayJson? TodayReading,
  IReadOnlyList<BibleTestamentProgressJson> TestamentProgress,
  IReadOnlyList<BibleBookProgressJson> BookProgress,
  int PreviousCyclesCount,
  int CompletedCyclesCount,
  BibleChallengeAchievementsSummaryJson? AchievementsSummary);

/// <summary>
/// Resposta da consulta ao cronograma do ciclo ativo.
/// </summary>
/// <param name="CycleId">Identificador do ciclo ativo.</param>
/// <param name="ScheduleVersion">Versão atual do cronograma.</param>
/// <param name="TotalDays">Total de dias após aplicação do filtro.</param>
/// <param name="Page">Página atual (1-indexed).</param>
/// <param name="PageSize">Tamanho da página.</param>
/// <param name="StatusFilter">Filtro de status aplicado.</param>
/// <param name="Days">Dias do cronograma retornados.</param>
public sealed record BibleChallengeScheduleJson(
  Guid CycleId,
  int ScheduleVersion,
  int TotalDays,
  int Page,
  int PageSize,
  string StatusFilter,
  IReadOnlyList<BibleChallengeScheduleDayJson> Days);

/// <summary>
/// Capítulo completo com estado de conclusão dentro da leitura de um dia.
/// </summary>
/// <param name="Chapter">Metadados e versículos do capítulo.</param>
/// <param name="IsCompleted">Indica se o capítulo foi concluído no ciclo ativo.</param>
/// <param name="CompletedOnDate">Data local da conclusão, quando aplicável.</param>
public sealed record BibleDayChapterContentJson(
  BibleChapterTextJson Chapter,
  bool IsCompleted,
  DateOnly? CompletedOnDate);

/// <summary>
/// Resposta com a leitura completa (em lote) de um dia do cronograma.
/// </summary>
/// <param name="CycleId">Identificador do ciclo ativo.</param>
/// <param name="DayNumber">Número do dia no cronograma.</param>
/// <param name="ScheduledDate">Data prevista para leitura.</param>
/// <param name="TotalVerses">Soma de versículos do dia.</param>
/// <param name="IsCompleted">Indica se todos os capítulos do dia foram concluídos.</param>
/// <param name="Chapters">Capítulos completos do dia com seus versículos.</param>
public sealed record BibleDayReadingJson(
  Guid CycleId,
  int DayNumber,
  DateOnly ScheduledDate,
  int TotalVerses,
  bool IsCompleted,
  IReadOnlyList<BibleDayChapterContentJson> Chapters);

/// <summary>
/// Resposta da marcação ou desmarcação de conclusão de um capítulo individual.
/// </summary>
/// <param name="CycleId">Identificador do ciclo atualizado.</param>
/// <param name="CanonicalIndex">Índice canônico global do capítulo.</param>
/// <param name="IsCompleted">Estado final de conclusão do capítulo.</param>
/// <param name="CompletedOnDate">Data local da conclusão, quando marcado.</param>
/// <param name="AssociatedDayNumber">Dia do cronograma associado ao capítulo, quando existir.</param>
/// <param name="AssociatedDayCompleted">Indica se o dia associado está 100% concluído.</param>
/// <param name="DayJustCompleted">Indica se o dia associado acabou de ser concluído nesta chamada.</param>
/// <param name="CompletedChapters">Total de capítulos concluídos no ciclo.</param>
/// <param name="TotalChapters">Total de capítulos do plano (1.301).</param>
/// <param name="CompletionPercentage">Percentual concluído do ciclo (0 a 100).</param>
/// <param name="CycleStatus">Status final do ciclo (<c>Active</c> ou <c>Completed</c>).</param>
/// <param name="CycleJustCompleted">Indica se o ciclo atingiu 1.301 capítulos nesta chamada.</param>
public sealed record ChapterCompletionUpdateJson(
  Guid CycleId,
  int CanonicalIndex,
  bool IsCompleted,
  DateOnly? CompletedOnDate,
  int? AssociatedDayNumber,
  bool AssociatedDayCompleted,
  bool DayJustCompleted,
  int CompletedChapters,
  int TotalChapters,
  double CompletionPercentage,
  string CycleStatus,
  bool CycleJustCompleted);

/// <summary>
/// Resposta da conclusão em lote de todos os capítulos pendentes de um dia do cronograma.
/// </summary>
/// <param name="CycleId">Identificador do ciclo atualizado.</param>
/// <param name="DayNumber">Número do dia concluído.</param>
/// <param name="NewlyCompletedChapterIndices">Índices canônicos marcados nesta operação.</param>
/// <param name="DayJustCompleted">Indica se o dia passou de pendente para concluído nesta operação.</param>
/// <param name="CompletedChapters">Total de capítulos concluídos no ciclo.</param>
/// <param name="TotalChapters">Total de capítulos do plano (1.301).</param>
/// <param name="CompletionPercentage">Percentual concluído do ciclo (0 a 100).</param>
/// <param name="CycleStatus">Status final do ciclo.</param>
/// <param name="CycleJustCompleted">Indica se o ciclo atingiu 1.301 capítulos nesta operação.</param>
public sealed record CompleteChallengeDayResultJson(
  Guid CycleId,
  int DayNumber,
  IReadOnlyList<int> NewlyCompletedChapterIndices,
  bool DayJustCompleted,
  int CompletedChapters,
  int TotalChapters,
  double CompletionPercentage,
  string CycleStatus,
  bool CycleJustCompleted);

/// <summary>
/// Resposta da pré-visualização ou aplicação do recálculo de ritmo por compressão.
/// </summary>
/// <param name="CycleId">Identificador do ciclo.</param>
/// <param name="PreviewOnly">Indica se foi apenas pré-visualização.</param>
/// <param name="ScheduleVersion">Versão atual do cronograma.</param>
/// <param name="RecalculationCount">Total acumulado de recálculos aplicados.</param>
/// <param name="EffectiveTargetEndDate">Data final efetiva do cronograma.</param>
/// <param name="RemainingChapters">Capítulos pendentes redistribuídos.</param>
/// <param name="RemainingDays">Dias alocados para os capítulos pendentes.</param>
/// <param name="AverageChaptersPerDay">Média de capítulos por dia nos dias pendentes.</param>
/// <param name="AverageVersesPerDay">Média de versículos por dia nos dias pendentes.</param>
/// <param name="MaxChaptersInSingleDay">Máximo de capítulos em um único dia pendente.</param>
/// <param name="PreservedCompletedDaysCount">Dias já concluídos preservados no cronograma.</param>
/// <param name="TargetEndDateChanged">Indica se a data final foi alterada.</param>
public sealed record RecalculatePaceResultJson(
  Guid CycleId,
  bool PreviewOnly,
  int ScheduleVersion,
  int RecalculationCount,
  DateOnly EffectiveTargetEndDate,
  int RemainingChapters,
  int RemainingDays,
  double AverageChaptersPerDay,
  double AverageVersesPerDay,
  int MaxChaptersInSingleDay,
  int PreservedCompletedDaysCount,
  bool TargetEndDateChanged);

/// <summary>
/// Resposta do reinício do Desafio da Bíblia em 1 Ano.
/// </summary>
/// <param name="ArchivedCycleId">Identificador do ciclo anterior arquivado, quando existente.</param>
/// <param name="NewChallenge">Visão consolidada do novo ciclo ativo iniciado.</param>
public sealed record RestartBibleChallengeResultJson(
  Guid? ArchivedCycleId,
  ActiveBibleChallengeJson NewChallenge);

/// <summary>
/// Resposta contendo o histórico de ciclos encerrados (concluídos e arquivados) do usuário.
/// </summary>
/// <param name="Cycles">Lista ordenada do mais recente para o mais antigo.</param>
public sealed record BibleChallengeCyclesJson(
  IReadOnlyList<BibleChallengeCycleSummaryJson> Cycles);
