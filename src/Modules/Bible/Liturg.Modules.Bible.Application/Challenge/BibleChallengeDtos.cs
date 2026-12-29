namespace Liturg.Modules.Bible.Application.Challenge;

/// <summary>
/// Versículo individual de um capítulo bíblico retornado pela camada Application.
/// </summary>
/// <param name="Number">Número do versículo dentro do capítulo.</param>
/// <param name="Text">Texto integral do versículo.</param>
public sealed record BibleVerseDto(
  int Number,
  string Text);

/// <summary>
/// Texto integral e metadados canônicos de um capítulo da Bíblia Católica.
/// </summary>
/// <param name="CanonicalIndex">Índice sequencial canônico global do capítulo (1 a 1.301).</param>
/// <param name="BookOrder">Ordem canônica do livro no cânon católico (1 a 73).</param>
/// <param name="BookAbbreviation">Abreviação canônica CNBB do livro (ex.: <c>Gn</c>, <c>Sl</c>, <c>Jo</c>).</param>
/// <param name="BookName">Nome oficial em Português do Brasil do livro.</param>
/// <param name="ChapterNumber">Número do capítulo dentro do livro.</param>
/// <param name="VerseCount">Quantidade total de versículos do capítulo.</param>
/// <param name="CorpusVersion">Identificador da versão do corpus bíblico ingerido.</param>
/// <param name="TranslationName">Nome oficial da tradução bíblica.</param>
/// <param name="ContentHash">Hash SHA-256 determinístico usado para cache HTTP (<c>ETag</c>).</param>
/// <param name="Verses">Versículos do capítulo em ordem crescente.</param>
public sealed record BibleChapterTextDto(
  int CanonicalIndex,
  int BookOrder,
  string BookAbbreviation,
  string BookName,
  int ChapterNumber,
  int VerseCount,
  string CorpusVersion,
  string TranslationName,
  string ContentHash,
  IReadOnlyList<BibleVerseDto> Verses);

/// <summary>
/// Resumo de um ciclo do Desafio da Bíblia em 1 Ano (ativo, concluído ou arquivado).
/// </summary>
/// <param name="Id">Identificador único do ciclo.</param>
/// <param name="Status">Status do ciclo (<c>Active</c>, <c>Completed</c> ou <c>Archived</c>).</param>
/// <param name="StartDate">Data de início configurada para o ciclo.</param>
/// <param name="TargetEndDate">Data final prevista do ciclo.</param>
/// <param name="CurrentScheduleVersion">Versão atual do cronograma do ciclo.</param>
/// <param name="RecalculationCount">Quantidade de recálculos de ritmo aplicados no ciclo.</param>
/// <param name="CompletedChapters">Quantidade de capítulos concluídos no ciclo.</param>
/// <param name="TotalChapters">Quantidade total de capítulos esperados (1.301).</param>
/// <param name="CompletionPercentage">Percentual de conclusão do ciclo (0 a 100).</param>
/// <param name="StartedAtUtc">Instante UTC de início do ciclo.</param>
/// <param name="CompletedAtUtc">Instante UTC de conclusão do ciclo, quando concluído.</param>
/// <param name="ArchivedAtUtc">Instante UTC de arquivamento do ciclo, quando arquivado.</param>
public sealed record BibleChallengeCycleSummaryDto(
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
/// Referência leve de um capítulo dentro de um dia do cronograma do desafio (sem o texto dos versículos).
/// </summary>
/// <param name="CanonicalIndex">Índice canônico global do capítulo (1 a 1.301).</param>
/// <param name="BookOrder">Ordem canônica do livro (1 a 73).</param>
/// <param name="BookAbbreviation">Abreviação canônica CNBB do livro.</param>
/// <param name="BookName">Nome oficial em Português do Brasil do livro.</param>
/// <param name="ChapterNumber">Número do capítulo dentro do livro.</param>
/// <param name="VerseCount">Quantidade de versículos do capítulo.</param>
/// <param name="IsCompleted">Indica se o capítulo foi marcado como concluído no ciclo.</param>
/// <param name="CompletedOnDate">Data local em que o capítulo foi concluído, quando aplicável.</param>
public sealed record BibleChallengeDayChapterRefDto(
  int CanonicalIndex,
  int BookOrder,
  string BookAbbreviation,
  string BookName,
  int ChapterNumber,
  int VerseCount,
  bool IsCompleted,
  DateOnly? CompletedOnDate);

/// <summary>
/// Representação resumida de um dia do cronograma do desafio com o estado de conclusão de cada capítulo.
/// </summary>
/// <param name="DayNumber">Número sequencial do dia no cronograma atual (1..D).</param>
/// <param name="ScheduledDate">Data prevista para leitura deste dia.</param>
/// <param name="TotalVerses">Soma de versículos dos capítulos atribuídos ao dia.</param>
/// <param name="CompletedChapters">Quantidade de capítulos já concluídos neste dia.</param>
/// <param name="TotalChapters">Quantidade total de capítulos atribuídos ao dia.</param>
/// <param name="IsCompleted">Indica se 100% dos capítulos deste dia foram concluídos.</param>
/// <param name="Chapters">Capítulos atribuídos ao dia em ordem canônica.</param>
public sealed record BibleChallengeScheduleDayDto(
  int DayNumber,
  DateOnly ScheduledDate,
  int TotalVerses,
  int CompletedChapters,
  int TotalChapters,
  bool IsCompleted,
  IReadOnlyList<BibleChallengeDayChapterRefDto> Chapters);

/// <summary>
/// Progresso consolidado de um livro canônico da Bíblia Católica dentro do ciclo ativo.
/// </summary>
/// <param name="BookOrder">Ordem canônica do livro (1 a 73).</param>
/// <param name="Abbreviation">Abreviação canônica CNBB do livro.</param>
/// <param name="CanonicalName">Nome oficial em Português do Brasil do livro.</param>
/// <param name="Testament">Código do testamento (<c>OldTestament</c> ou <c>NewTestament</c>).</param>
/// <param name="IsDeuterocanonical">Indica se o livro é deuterocanônico.</param>
/// <param name="CompletedChapters">Capítulos concluídos no livro.</param>
/// <param name="TotalChapters">Total de capítulos do livro.</param>
/// <param name="CompletionPercentage">Percentual concluído do livro (0 a 100).</param>
/// <param name="IsCompleted">Indica se o livro foi integralmente concluído.</param>
public sealed record BibleBookProgressDto(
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
/// Progresso consolidado de leitura por Testamento (Antigo: 46 livros; Novo: 27 livros).
/// </summary>
/// <param name="Testament">Código do testamento (<c>OldTestament</c> ou <c>NewTestament</c>).</param>
/// <param name="Label">Rótulo em Português do Brasil do testamento.</param>
/// <param name="CompletedBooks">Livros integralmente concluídos no testamento.</param>
/// <param name="TotalBooks">Total de livros do testamento.</param>
/// <param name="CompletedChapters">Capítulos concluídos no testamento.</param>
/// <param name="TotalChapters">Total de capítulos do testamento.</param>
/// <param name="CompletionPercentage">Percentual de capítulos concluídos no testamento (0 a 100).</param>
public sealed record BibleTestamentProgressDto(
  string Testament,
  string Label,
  int CompletedBooks,
  int TotalBooks,
  int CompletedChapters,
  int TotalChapters,
  double CompletionPercentage);

/// <summary>
/// Indicadores de ritmo e sequência (<i>streak</i>) do ciclo ativo na data de referência.
/// </summary>
/// <param name="Status">Status de ritmo (<c>EmDia</c>, <c>Adiantado</c>, <c>Atrasado</c> ou <c>PrazoVencido</c>).</param>
/// <param name="DaysBehind">Dias em atraso (0 quando não atrasado nem vencido).</param>
/// <param name="DaysAhead">Dias futuros concluídos antecipadamente (0 quando não adiantado).</param>
/// <param name="CompletedDays">Total de dias do cronograma atual 100% concluídos.</param>
/// <param name="TotalScheduledDays">Total de dias no cronograma atual.</param>
/// <param name="CurrentStreakDays">Sequência atual de dias consecutivos com leitura.</param>
/// <param name="LongestStreakDays">Maior sequência histórica de dias consecutivos com leitura no ciclo.</param>
/// <param name="IsDeadlineExpired">Indica se o prazo final previsto já foi ultrapassado com capítulos pendentes.</param>
public sealed record BibleChallengePaceDto(
  string Status,
  int DaysBehind,
  int DaysAhead,
  int CompletedDays,
  int TotalScheduledDays,
  int CurrentStreakDays,
  int LongestStreakDays,
  bool IsDeadlineExpired);

/// <summary>
/// Resumo acumulado (<i>all-time</i>) de conquistas entre todos os ciclos da conta no Desafio da Bíblia.
/// </summary>
/// <param name="TotalCompletedDays">Total acumulado de dias 100% concluídos em todos os ciclos.</param>
/// <param name="LongestStreakDays">Maior sequência consecutiva de dias com leitura alcançada em qualquer ciclo.</param>
/// <param name="PentateuchCompletedBooks">Livros do Pentateuco (ordens 1 a 5) concluídos em ao menos um ciclo.</param>
/// <param name="GospelsCompletedBooks">Evangelhos (ordens 47 a 50) concluídos em ao menos um ciclo.</param>
/// <param name="OldTestamentCompletedBooks">Livros do Antigo Testamento concluídos em ao menos um ciclo (máx. 46).</param>
/// <param name="NewTestamentCompletedBooks">Livros do Novo Testamento concluídos em ao menos um ciclo (máx. 27).</param>
/// <param name="CompletedCyclesCount">Total de ciclos integralmente concluídos (1.301 capítulos).</param>
public sealed record BibleChallengeAchievementsSummaryDto(
  int TotalCompletedDays,
  int LongestStreakDays,
  int PentateuchCompletedBooks,
  int GospelsCompletedBooks,
  int OldTestamentCompletedBooks,
  int NewTestamentCompletedBooks,
  int CompletedCyclesCount);

/// <summary>
/// Visão consolidada do estado do Desafio da Bíblia em 1 Ano para o usuário autenticado.
/// </summary>
/// <param name="HasActiveChallenge">Indica se existe um ciclo ativo em andamento.</param>
/// <param name="ActiveCycle">Resumo do ciclo ativo, ou <c>null</c> quando não há ciclo ativo.</param>
/// <param name="Pace">Indicadores de ritmo e sequência do ciclo ativo, ou <c>null</c>.</param>
/// <param name="TodayReading">Leitura recomendada para a data de referência, ou <c>null</c>.</param>
/// <param name="TestamentProgress">Progresso consolidado do Antigo e Novo Testamentos.</param>
/// <param name="BookProgress">Progresso detalhado dos 73 livros em ordem canônica.</param>
/// <param name="PreviousCyclesCount">Quantidade total de ciclos encerrados (concluídos ou arquivados).</param>
/// <param name="CompletedCyclesCount">Quantidade de ciclos integralmente concluídos (1.301 capítulos).</param>
/// <param name="AchievementsSummary">Resumo acumulado entre todos os ciclos da conta para avaliação de conquistas.</param>
public sealed record ActiveBibleChallengeDto(
  bool HasActiveChallenge,
  BibleChallengeCycleSummaryDto? ActiveCycle,
  BibleChallengePaceDto? Pace,
  BibleChallengeScheduleDayDto? TodayReading,
  IReadOnlyList<BibleTestamentProgressDto> TestamentProgress,
  IReadOnlyList<BibleBookProgressDto> BookProgress,
  int PreviousCyclesCount,
  int CompletedCyclesCount,
  BibleChallengeAchievementsSummaryDto AchievementsSummary);

/// <summary>
/// Página ou listagem completa dos dias do cronograma do ciclo ativo.
/// </summary>
/// <param name="CycleId">Identificador do ciclo ativo.</param>
/// <param name="ScheduleVersion">Versão atual do cronograma.</param>
/// <param name="TotalDays">Total de dias no cronograma após o filtro aplicado.</param>
/// <param name="Page">Número da página retornada (1-indexed).</param>
/// <param name="PageSize">Quantidade máxima de dias por página.</param>
/// <param name="StatusFilter">Filtro aplicado (<c>todos</c>, <c>pendentes</c> ou <c>concluidos</c>).</param>
/// <param name="Days">Dias do cronograma na página solicitada.</param>
public sealed record BibleChallengeSchedulePageDto(
  Guid CycleId,
  int ScheduleVersion,
  int TotalDays,
  int Page,
  int PageSize,
  string StatusFilter,
  IReadOnlyList<BibleChallengeScheduleDayDto> Days);

/// <summary>
/// Capítulo bíblico com texto integral acrescido do estado de conclusão no ciclo ativo.
/// </summary>
/// <param name="Chapter">Metadados e versículos completos do capítulo.</param>
/// <param name="IsCompleted">Indica se o capítulo está concluído no ciclo ativo.</param>
/// <param name="CompletedOnDate">Data local em que o capítulo foi concluído, quando aplicável.</param>
public sealed record BibleDayChapterContentDto(
  BibleChapterTextDto Chapter,
  bool IsCompleted,
  DateOnly? CompletedOnDate);

/// <summary>
/// Leitura completa (textos em lote) de um dia específico do cronograma do desafio.
/// </summary>
/// <param name="CycleId">Identificador do ciclo ativo.</param>
/// <param name="DayNumber">Número sequencial do dia no cronograma atual.</param>
/// <param name="ScheduledDate">Data prevista para este dia.</param>
/// <param name="TotalVerses">Total de versículos somados dos capítulos do dia.</param>
/// <param name="IsCompleted">Indica se todos os capítulos do dia estão concluídos.</param>
/// <param name="Chapters">Lista ordenada dos capítulos completos do dia com seus versículos.</param>
public sealed record BibleDayReadingDto(
  Guid CycleId,
  int DayNumber,
  DateOnly ScheduledDate,
  int TotalVerses,
  bool IsCompleted,
  IReadOnlyList<BibleDayChapterContentDto> Chapters);

/// <summary>
/// Resultado retornado após marcar ou desmarcar a conclusão de um capítulo individual.
/// </summary>
/// <param name="CycleId">Identificador do ciclo alterado.</param>
/// <param name="CanonicalIndex">Índice canônico global do capítulo alterado (1 a 1.301).</param>
/// <param name="IsCompleted">Estado final de conclusão do capítulo.</param>
/// <param name="CompletedOnDate">Data local registrada para a conclusão, ou <c>null</c> quando desmarcado.</param>
/// <param name="AssociatedDayNumber">Número do dia do cronograma que contém o capítulo, se existir.</param>
/// <param name="AssociatedDayCompleted">Indica se o dia associado está 100% concluído após a operação.</param>
/// <param name="DayJustCompleted">Indica se o dia associado acabou de ser concluído nesta operação.</param>
/// <param name="CompletedChapters">Total de capítulos concluídos no ciclo após a operação.</param>
/// <param name="TotalChapters">Total de capítulos do plano canônico (1.301).</param>
/// <param name="CompletionPercentage">Percentual concluído do ciclo (0 a 100).</param>
/// <param name="CycleStatus">Status final do ciclo (<c>Active</c> ou <c>Completed</c>).</param>
/// <param name="CycleJustCompleted">Indica se o ciclo atingiu 1.301 capítulos e foi concluído nesta operação.</param>
public sealed record ChapterCompletionUpdateDto(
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
/// Resultado retornado após concluir em lote todos os capítulos pendentes de um dia do cronograma.
/// </summary>
/// <param name="CycleId">Identificador do ciclo alterado.</param>
/// <param name="DayNumber">Número do dia concluído.</param>
/// <param name="NewlyCompletedChapterIndices">Índices canônicos efetivamente marcados nesta operação.</param>
/// <param name="DayJustCompleted">Indica se o dia passou de pendente para concluído nesta operação.</param>
/// <param name="CompletedChapters">Total de capítulos concluídos no ciclo após a operação.</param>
/// <param name="TotalChapters">Total de capítulos do plano canônico (1.301).</param>
/// <param name="CompletionPercentage">Percentual concluído do ciclo (0 a 100).</param>
/// <param name="CycleStatus">Status final do ciclo (<c>Active</c> ou <c>Completed</c>).</param>
/// <param name="CycleJustCompleted">Indica se o ciclo atingiu 1.301 capítulos e foi concluído nesta operação.</param>
public sealed record CompleteChallengeDayResultDto(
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
/// Resultado da pré-visualização ou aplicação do recálculo de ritmo por compressão (ADR-0053).
/// </summary>
/// <param name="CycleId">Identificador do ciclo avaliado/atualizado.</param>
/// <param name="PreviewOnly">Indica se o recálculo foi apenas pré-visualizado sem alterar o banco.</param>
/// <param name="ScheduleVersion">Versão atual do cronograma (incrementada quando <paramref name="PreviewOnly"/> é <c>false</c>).</param>
/// <param name="RecalculationCount">Quantidade acumulada de recálculos aplicados no ciclo.</param>
/// <param name="EffectiveTargetEndDate">Data final efetiva considerada no cronograma resultante.</param>
/// <param name="RemainingChapters">Quantidade de capítulos pendentes redistribuídos em ordem canônica.</param>
/// <param name="RemainingDays">Quantidade de dias alocados para os capítulos pendentes.</param>
/// <param name="AverageChaptersPerDay">Média de capítulos por dia nos dias pendentes.</param>
/// <param name="AverageVersesPerDay">Média de versículos por dia nos dias pendentes.</param>
/// <param name="MaxChaptersInSingleDay">Maior quantidade de capítulos concentrada em um único dia pendente.</param>
/// <param name="PreservedCompletedDaysCount">Quantidade de dias já concluídos preservados no cronograma.</param>
/// <param name="TargetEndDateChanged">Indica se a data final foi alterada em relação à anterior.</param>
public sealed record RecalculatePaceResultDto(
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
/// Resultado do reinício do Desafio da Bíblia em 1 Ano com arquivamento do ciclo ativo anterior.
/// </summary>
/// <param name="ArchivedCycleId">Identificador do ciclo anteriormente ativo que foi arquivado, ou <c>null</c> se não havia ciclo ativo.</param>
/// <param name="NewChallenge">Visão consolidada do novo ciclo ativo recém-iniciado.</param>
public sealed record RestartBibleChallengeResultDto(
  Guid? ArchivedCycleId,
  ActiveBibleChallengeDto NewChallenge);
