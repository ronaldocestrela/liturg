using Liturg.Client.Shared.ApiContracts;
using Liturg.Client.Shared.Services;
using Liturg.SharedKernel;

namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Contrato do cliente HTTP responsável pela comunicação com os endpoints <c>/api/v1/biblia/*</c>.
/// </summary>
public interface IBibleChallengeApiClient
{
  /// <summary>
  /// Consulta o resumo acumulado de conquistas do Desafio da Bíblia do usuário autenticado.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com <see cref="BibleChallengeAchievementsSnapshot"/> ou falha previsível.</returns>
  Task<Result<BibleChallengeAchievementsSnapshot>> GetAchievementsSummaryAsync(CancellationToken ct = default);

  /// <summary>
  /// Obtém a visão consolidada completa do Desafio da Bíblia para o usuário autenticado.
  /// </summary>
  /// <param name="referenceDate">Data local de referência do cliente.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Estado consolidado do desafio ativo e métricas.</returns>
  Task<Result<ActiveBibleChallengeJson>> GetActiveChallengeAsync(DateOnly? referenceDate = null, CancellationToken ct = default);

  /// <summary>
  /// Inicia um novo ciclo do Desafio da Bíblia em 1 Ano.
  /// </summary>
  /// <param name="startDate">Data de início configurada.</param>
  /// <param name="referenceDate">Data local de referência.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Visão consolidada do ciclo recém-criado.</returns>
  Task<Result<ActiveBibleChallengeJson>> StartChallengeAsync(
    DateOnly? startDate = null,
    DateOnly? referenceDate = null,
    CancellationToken ct = default);

  /// <summary>
  /// Arquiva o ciclo ativo atual e inicia um novo ciclo.
  /// </summary>
  /// <param name="startDate">Data de início do novo ciclo.</param>
  /// <param name="referenceDate">Data local de referência.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Identificador do ciclo arquivado e visão do novo ciclo.</returns>
  Task<Result<RestartBibleChallengeResultJson>> RestartChallengeAsync(
    DateOnly? startDate = null,
    DateOnly? referenceDate = null,
    CancellationToken ct = default);

  /// <summary>
  /// Consulta os dias do cronograma do ciclo ativo.
  /// </summary>
  /// <param name="page">Página opcional (1-indexed).</param>
  /// <param name="pageSize">Tamanho da página opcional.</param>
  /// <param name="status">Filtro opcional (<c>todos</c>, <c>pendentes</c>, <c>concluidos</c>).</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Página do cronograma com o estado de cada dia.</returns>
  Task<Result<BibleChallengeScheduleJson>> GetScheduleAsync(
    int? page = null,
    int? pageSize = null,
    string? status = null,
    CancellationToken ct = default);

  /// <summary>
  /// Obtém em lote os capítulos e versículos de um dia específico do cronograma.
  /// </summary>
  /// <param name="dayNumber">Número sequencial do dia.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Leitura completa do dia.</returns>
  Task<Result<BibleDayReadingJson>> GetDayReadingAsync(int dayNumber, CancellationToken ct = default);

  /// <summary>
  /// Obtém o texto integral imutável de um capítulo canônico (1 a 1.301).
  /// </summary>
  /// <param name="canonicalIndex">Índice canônico global do capítulo.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Metadados e versículos do capítulo.</returns>
  Task<Result<BibleChapterTextJson>> GetChapterTextAsync(int canonicalIndex, CancellationToken ct = default);

  /// <summary>
  /// Marca ou desmarca a conclusão de um capítulo individual no ciclo ativo.
  /// </summary>
  /// <param name="canonicalIndex">Índice canônico global do capítulo.</param>
  /// <param name="isCompleted"><c>true</c> para concluir; <c>false</c> para desmarcar.</param>
  /// <param name="completedOnDate">Data local da leitura.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Estado atualizado do capítulo, do dia e do ciclo.</returns>
  Task<Result<ChapterCompletionUpdateJson>> SetChapterCompletionAsync(
    int canonicalIndex,
    bool isCompleted,
    DateOnly? completedOnDate = null,
    CancellationToken ct = default);

  /// <summary>
  /// Conclui em lote todos os capítulos pendentes de um dia do cronograma.
  /// </summary>
  /// <param name="dayNumber">Número do dia no cronograma.</param>
  /// <param name="completedOnDate">Data local da conclusão.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Resumo da conclusão em lote.</returns>
  Task<Result<CompleteChallengeDayResultJson>> CompleteDayAsync(
    int dayNumber,
    DateOnly? completedOnDate = null,
    CancellationToken ct = default);

  /// <summary>
  /// Pré-visualiza ou aplica o recálculo de ritmo por compressão.
  /// </summary>
  /// <param name="newTargetEndDate">Nova data final opcional (obrigatória se prazo vencido).</param>
  /// <param name="referenceDate">Data local de referência.</param>
  /// <param name="previewOnly"><c>true</c> para apenas pré-visualizar.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Métricas do cronograma recalculado ou erro previsível (ex.: <c>BibleChallenge.DeadlineExpired</c>).</returns>
  Task<Result<RecalculatePaceResultJson>> RecalculatePaceAsync(
    DateOnly? newTargetEndDate = null,
    DateOnly? referenceDate = null,
    bool previewOnly = false,
    CancellationToken ct = default);

  /// <summary>
  /// Lista o histórico de ciclos concluídos e arquivados da conta autenticada.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Lista ordenada do mais recente para o mais antigo.</returns>
  Task<Result<IReadOnlyList<BibleChallengeCycleSummaryJson>>> ListCyclesAsync(CancellationToken ct = default);
}
