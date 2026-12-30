using Liturg.Modules.Bible.Application.Challenge;

namespace Liturg.Modules.Bible.Api;

/// <summary>
/// Corpo opcional da requisição para iniciar um novo ciclo do Desafio da Bíblia em 1 Ano.
/// </summary>
/// <param name="StartDate">Data de início desejada pelo usuário (padrão: data de referência ou hoje).</param>
/// <param name="ReferenceDate">Data local de referência do cliente para cálculo inicial de ritmo e leitura de hoje.</param>
public sealed record StartBibleChallengeRequest(
  DateOnly? StartDate = null,
  DateOnly? ReferenceDate = null);

/// <summary>
/// Corpo opcional da requisição para reiniciar o desafio arquivando o ciclo ativo anterior.
/// </summary>
/// <param name="StartDate">Data de início do novo ciclo (padrão: data de referência ou hoje).</param>
/// <param name="ReferenceDate">Data local de referência do cliente.</param>
public sealed record RestartBibleChallengeRequest(
  DateOnly? StartDate = null,
  DateOnly? ReferenceDate = null);

/// <summary>
/// Corpo da requisição para marcar ou desmarcar a conclusão de um capítulo individual.
/// </summary>
/// <param name="IsCompleted"><c>true</c> para marcar como concluído; <c>false</c> para desmarcar.</param>
/// <param name="CompletedOnDate">Data local em que a leitura foi realizada (padrão: data UTC atual).</param>
public sealed record SetChapterCompletionRequest(
  bool IsCompleted,
  DateOnly? CompletedOnDate = null);

/// <summary>
/// Corpo opcional da requisição para concluir em lote todos os capítulos pendentes de um dia do cronograma.
/// </summary>
/// <param name="CompletedOnDate">Data local em que a leitura do dia foi concluída (padrão: data UTC atual).</param>
public sealed record CompleteChallengeDayRequest(
  DateOnly? CompletedOnDate = null);

/// <summary>
/// Corpo opcional da requisição para pré-visualizar ou aplicar o recálculo de ritmo por compressão.
/// </summary>
/// <param name="NewTargetEndDate">Nova data final opcional (obrigatória quando o prazo original já venceu).</param>
/// <param name="ReferenceDate">Data local de referência do cliente (padrão: data UTC atual).</param>
/// <param name="PreviewOnly">Quando <c>true</c>, retorna apenas a prévia sem alterar o cronograma persistido.</param>
public sealed record RecalculateBibleChallengePaceRequest(
  DateOnly? NewTargetEndDate = null,
  DateOnly? ReferenceDate = null,
  bool PreviewOnly = false);

/// <summary>
/// Versículo individual retornado pela API do módulo <c>Bible</c>.
/// </summary>
/// <param name="Number">Número do versículo dentro do capítulo.</param>
/// <param name="Text">Texto integral do versículo.</param>
public sealed record BibleVerseResponse(int Number, string Text)
{
  /// <summary>
  /// Converte <see cref="BibleVerseDto"/> em contrato HTTP.
  /// </summary>
  public static BibleVerseResponse FromDto(BibleVerseDto dto) =>
    new(dto.Number, dto.Text);
}

/// <summary>
/// Resposta HTTP contendo os metadados canônicos e os versículos integrais de um capítulo bíblico.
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
public sealed record BibleChapterTextResponse(
  int CanonicalIndex,
  int BookOrder,
  string BookAbbreviation,
  string BookName,
  int ChapterNumber,
  int VerseCount,
  string CorpusVersion,
  string TranslationName,
  string ContentHash,
  IReadOnlyList<BibleVerseResponse> Verses)
{
  /// <summary>
  /// Converte <see cref="BibleChapterTextDto"/> em contrato HTTP.
  /// </summary>
  public static BibleChapterTextResponse FromDto(BibleChapterTextDto dto) =>
    new(
      dto.CanonicalIndex,
      dto.BookOrder,
      dto.BookAbbreviation,
      dto.BookName,
      dto.ChapterNumber,
      dto.VerseCount,
      dto.CorpusVersion,
      dto.TranslationName,
      dto.ContentHash,
      dto.Verses.Select(BibleVerseResponse.FromDto).ToArray());
}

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
public sealed record BibleChallengeCycleSummaryResponse(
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
  DateTimeOffset? ArchivedAtUtc)
{
  /// <summary>
  /// Converte <see cref="BibleChallengeCycleSummaryDto"/> em contrato HTTP.
  /// </summary>
  public static BibleChallengeCycleSummaryResponse FromDto(BibleChallengeCycleSummaryDto dto) =>
    new(
      dto.Id,
      dto.Status,
      dto.StartDate,
      dto.TargetEndDate,
      dto.CurrentScheduleVersion,
      dto.RecalculationCount,
      dto.CompletedChapters,
      dto.TotalChapters,
      dto.CompletionPercentage,
      dto.StartedAtUtc,
      dto.CompletedAtUtc,
      dto.ArchivedAtUtc);
}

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
public sealed record BibleChallengeDayChapterRefResponse(
  int CanonicalIndex,
  int BookOrder,
  string BookAbbreviation,
  string BookName,
  int ChapterNumber,
  int VerseCount,
  bool IsCompleted,
  DateOnly? CompletedOnDate)
{
  /// <summary>
  /// Converte <see cref="BibleChallengeDayChapterRefDto"/> em contrato HTTP.
  /// </summary>
  public static BibleChallengeDayChapterRefResponse FromDto(BibleChallengeDayChapterRefDto dto) =>
    new(
      dto.CanonicalIndex,
      dto.BookOrder,
      dto.BookAbbreviation,
      dto.BookName,
      dto.ChapterNumber,
      dto.VerseCount,
      dto.IsCompleted,
      dto.CompletedOnDate);
}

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
public sealed record BibleChallengeScheduleDayResponse(
  int DayNumber,
  DateOnly ScheduledDate,
  int TotalVerses,
  int CompletedChapters,
  int TotalChapters,
  bool IsCompleted,
  IReadOnlyList<BibleChallengeDayChapterRefResponse> Chapters)
{
  /// <summary>
  /// Converte <see cref="BibleChallengeScheduleDayDto"/> em contrato HTTP.
  /// </summary>
  public static BibleChallengeScheduleDayResponse FromDto(BibleChallengeScheduleDayDto dto) =>
    new(
      dto.DayNumber,
      dto.ScheduledDate,
      dto.TotalVerses,
      dto.CompletedChapters,
      dto.TotalChapters,
      dto.IsCompleted,
      dto.Chapters.Select(BibleChallengeDayChapterRefResponse.FromDto).ToArray());
}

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
public sealed record BibleBookProgressResponse(
  int BookOrder,
  string Abbreviation,
  string CanonicalName,
  string Testament,
  bool IsDeuterocanonical,
  int CompletedChapters,
  int TotalChapters,
  double CompletionPercentage,
  bool IsCompleted)
{
  /// <summary>
  /// Converte <see cref="BibleBookProgressDto"/> em contrato HTTP.
  /// </summary>
  public static BibleBookProgressResponse FromDto(BibleBookProgressDto dto) =>
    new(
      dto.BookOrder,
      dto.Abbreviation,
      dto.CanonicalName,
      dto.Testament,
      dto.IsDeuterocanonical,
      dto.CompletedChapters,
      dto.TotalChapters,
      dto.CompletionPercentage,
      dto.IsCompleted);
}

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
public sealed record BibleTestamentProgressResponse(
  string Testament,
  string Label,
  int CompletedBooks,
  int TotalBooks,
  int CompletedChapters,
  int TotalChapters,
  double CompletionPercentage)
{
  /// <summary>
  /// Converte <see cref="BibleTestamentProgressDto"/> em contrato HTTP.
  /// </summary>
  public static BibleTestamentProgressResponse FromDto(BibleTestamentProgressDto dto) =>
    new(
      dto.Testament,
      dto.Label,
      dto.CompletedBooks,
      dto.TotalBooks,
      dto.CompletedChapters,
      dto.TotalChapters,
      dto.CompletionPercentage);
}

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
public sealed record BibleChallengePaceResponse(
  string Status,
  int DaysBehind,
  int DaysAhead,
  int CompletedDays,
  int TotalScheduledDays,
  int CurrentStreakDays,
  int LongestStreakDays,
  bool IsDeadlineExpired)
{
  /// <summary>
  /// Converte <see cref="BibleChallengePaceDto"/> em contrato HTTP.
  /// </summary>
  public static BibleChallengePaceResponse FromDto(BibleChallengePaceDto dto) =>
    new(
      dto.Status,
      dto.DaysBehind,
      dto.DaysAhead,
      dto.CompletedDays,
      dto.TotalScheduledDays,
      dto.CurrentStreakDays,
      dto.LongestStreakDays,
      dto.IsDeadlineExpired);
}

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
public sealed record BibleChallengeAchievementsSummaryResponse(
  int TotalCompletedDays,
  int LongestStreakDays,
  int PentateuchCompletedBooks,
  int GospelsCompletedBooks,
  int OldTestamentCompletedBooks,
  int NewTestamentCompletedBooks,
  int CompletedCyclesCount)
{
  /// <summary>
  /// Converte <see cref="BibleChallengeAchievementsSummaryDto"/> em contrato HTTP.
  /// </summary>
  public static BibleChallengeAchievementsSummaryResponse FromDto(BibleChallengeAchievementsSummaryDto dto) =>
    new(
      dto.TotalCompletedDays,
      dto.LongestStreakDays,
      dto.PentateuchCompletedBooks,
      dto.GospelsCompletedBooks,
      dto.OldTestamentCompletedBooks,
      dto.NewTestamentCompletedBooks,
      dto.CompletedCyclesCount);
}

/// <summary>
/// Visão consolidada do Desafio da Bíblia em 1 Ano para o usuário autenticado.
/// </summary>
/// <param name="HasActiveChallenge">Indica se existe um ciclo ativo.</param>
/// <param name="ActiveCycle">Resumo do ciclo ativo, quando existir.</param>
/// <param name="Pace">Indicadores de ritmo e sequência, quando existir ciclo ativo.</param>
/// <param name="TodayReading">Leitura recomendada para hoje, quando existir ciclo ativo.</param>
/// <param name="TestamentProgress">Progresso por Testamento.</param>
/// <param name="BookProgress">Progresso dos 73 livros canônicos.</param>
/// <param name="PreviousCyclesCount">Total de ciclos encerrados (concluídos ou arquivados).</param>
/// <param name="CompletedCyclesCount">Total de ciclos concluídos integralmente.</param>
/// <param name="AchievementsSummary">Resumo acumulado entre todos os ciclos da conta para avaliação de conquistas.</param>
public sealed record ActiveBibleChallengeResponse(
  bool HasActiveChallenge,
  BibleChallengeCycleSummaryResponse? ActiveCycle,
  BibleChallengePaceResponse? Pace,
  BibleChallengeScheduleDayResponse? TodayReading,
  IReadOnlyList<BibleTestamentProgressResponse> TestamentProgress,
  IReadOnlyList<BibleBookProgressResponse> BookProgress,
  int PreviousCyclesCount,
  int CompletedCyclesCount,
  BibleChallengeAchievementsSummaryResponse AchievementsSummary)
{
  /// <summary>
  /// Converte <see cref="ActiveBibleChallengeDto"/> em contrato HTTP.
  /// </summary>
  public static ActiveBibleChallengeResponse FromDto(ActiveBibleChallengeDto dto) =>
    new(
      dto.HasActiveChallenge,
      dto.ActiveCycle is null ? null : BibleChallengeCycleSummaryResponse.FromDto(dto.ActiveCycle),
      dto.Pace is null ? null : BibleChallengePaceResponse.FromDto(dto.Pace),
      dto.TodayReading is null ? null : BibleChallengeScheduleDayResponse.FromDto(dto.TodayReading),
      dto.TestamentProgress.Select(BibleTestamentProgressResponse.FromDto).ToArray(),
      dto.BookProgress.Select(BibleBookProgressResponse.FromDto).ToArray(),
      dto.PreviousCyclesCount,
      dto.CompletedCyclesCount,
      BibleChallengeAchievementsSummaryResponse.FromDto(dto.AchievementsSummary));
}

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
public sealed record BibleChallengeScheduleResponse(
  Guid CycleId,
  int ScheduleVersion,
  int TotalDays,
  int Page,
  int PageSize,
  string StatusFilter,
  IReadOnlyList<BibleChallengeScheduleDayResponse> Days)
{
  /// <summary>
  /// Converte <see cref="BibleChallengeSchedulePageDto"/> em contrato HTTP.
  /// </summary>
  public static BibleChallengeScheduleResponse FromDto(BibleChallengeSchedulePageDto dto) =>
    new(
      dto.CycleId,
      dto.ScheduleVersion,
      dto.TotalDays,
      dto.Page,
      dto.PageSize,
      dto.StatusFilter,
      dto.Days.Select(BibleChallengeScheduleDayResponse.FromDto).ToArray());
}

/// <summary>
/// Capítulo completo com estado de conclusão dentro da leitura de um dia.
/// </summary>
/// <param name="Chapter">Metadados e versículos do capítulo.</param>
/// <param name="IsCompleted">Indica se o capítulo foi concluído no ciclo ativo.</param>
/// <param name="CompletedOnDate">Data local da conclusão, quando aplicável.</param>
public sealed record BibleDayChapterContentResponse(
  BibleChapterTextResponse Chapter,
  bool IsCompleted,
  DateOnly? CompletedOnDate)
{
  /// <summary>
  /// Converte <see cref="BibleDayChapterContentDto"/> em contrato HTTP.
  /// </summary>
  public static BibleDayChapterContentResponse FromDto(BibleDayChapterContentDto dto) =>
    new(
      BibleChapterTextResponse.FromDto(dto.Chapter),
      dto.IsCompleted,
      dto.CompletedOnDate);
}

/// <summary>
/// Resposta com a leitura completa (em lote) de um dia do cronograma.
/// </summary>
/// <param name="CycleId">Identificador do ciclo ativo.</param>
/// <param name="DayNumber">Número do dia no cronograma.</param>
/// <param name="ScheduledDate">Data prevista para leitura.</param>
/// <param name="TotalVerses">Soma de versículos do dia.</param>
/// <param name="IsCompleted">Indica se todos os capítulos do dia foram concluídos.</param>
/// <param name="Chapters">Capítulos completos do dia com seus versículos.</param>
public sealed record BibleDayReadingResponse(
  Guid CycleId,
  int DayNumber,
  DateOnly ScheduledDate,
  int TotalVerses,
  bool IsCompleted,
  IReadOnlyList<BibleDayChapterContentResponse> Chapters)
{
  /// <summary>
  /// Converte <see cref="BibleDayReadingDto"/> em contrato HTTP.
  /// </summary>
  public static BibleDayReadingResponse FromDto(BibleDayReadingDto dto) =>
    new(
      dto.CycleId,
      dto.DayNumber,
      dto.ScheduledDate,
      dto.TotalVerses,
      dto.IsCompleted,
      dto.Chapters.Select(BibleDayChapterContentResponse.FromDto).ToArray());
}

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
public sealed record ChapterCompletionUpdateResponse(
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
  bool CycleJustCompleted)
{
  /// <summary>
  /// Converte <see cref="ChapterCompletionUpdateDto"/> em contrato HTTP.
  /// </summary>
  public static ChapterCompletionUpdateResponse FromDto(ChapterCompletionUpdateDto dto) =>
    new(
      dto.CycleId,
      dto.CanonicalIndex,
      dto.IsCompleted,
      dto.CompletedOnDate,
      dto.AssociatedDayNumber,
      dto.AssociatedDayCompleted,
      dto.DayJustCompleted,
      dto.CompletedChapters,
      dto.TotalChapters,
      dto.CompletionPercentage,
      dto.CycleStatus,
      dto.CycleJustCompleted);
}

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
public sealed record CompleteChallengeDayResponse(
  Guid CycleId,
  int DayNumber,
  IReadOnlyList<int> NewlyCompletedChapterIndices,
  bool DayJustCompleted,
  int CompletedChapters,
  int TotalChapters,
  double CompletionPercentage,
  string CycleStatus,
  bool CycleJustCompleted)
{
  /// <summary>
  /// Converte <see cref="CompleteChallengeDayResultDto"/> em contrato HTTP.
  /// </summary>
  public static CompleteChallengeDayResponse FromDto(CompleteChallengeDayResultDto dto) =>
    new(
      dto.CycleId,
      dto.DayNumber,
      dto.NewlyCompletedChapterIndices,
      dto.DayJustCompleted,
      dto.CompletedChapters,
      dto.TotalChapters,
      dto.CompletionPercentage,
      dto.CycleStatus,
      dto.CycleJustCompleted);
}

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
public sealed record RecalculatePaceResponse(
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
  bool TargetEndDateChanged)
{
  /// <summary>
  /// Converte <see cref="RecalculatePaceResultDto"/> em contrato HTTP.
  /// </summary>
  public static RecalculatePaceResponse FromDto(RecalculatePaceResultDto dto) =>
    new(
      dto.CycleId,
      dto.PreviewOnly,
      dto.ScheduleVersion,
      dto.RecalculationCount,
      dto.EffectiveTargetEndDate,
      dto.RemainingChapters,
      dto.RemainingDays,
      dto.AverageChaptersPerDay,
      dto.AverageVersesPerDay,
      dto.MaxChaptersInSingleDay,
      dto.PreservedCompletedDaysCount,
      dto.TargetEndDateChanged);
}

/// <summary>
/// Resposta do reinício do Desafio da Bíblia em 1 Ano.
/// </summary>
/// <param name="ArchivedCycleId">Identificador do ciclo anterior arquivado, quando existente.</param>
/// <param name="NewChallenge">Visão consolidada do novo ciclo ativo iniciado.</param>
public sealed record RestartBibleChallengeResponse(
  Guid? ArchivedCycleId,
  ActiveBibleChallengeResponse NewChallenge)
{
  /// <summary>
  /// Converte <see cref="RestartBibleChallengeResultDto"/> em contrato HTTP.
  /// </summary>
  public static RestartBibleChallengeResponse FromDto(RestartBibleChallengeResultDto dto) =>
    new(
      dto.ArchivedCycleId,
      ActiveBibleChallengeResponse.FromDto(dto.NewChallenge));
}

/// <summary>
/// Resposta contendo o histórico de ciclos encerrados (concluídos e arquivados) do usuário.
/// </summary>
/// <param name="Cycles">Lista ordenada do mais recente para o mais antigo.</param>
public sealed record BibleChallengeCyclesResponse(
  IReadOnlyList<BibleChallengeCycleSummaryResponse> Cycles);
