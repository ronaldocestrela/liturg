using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Domain.Chat;

/// <summary>
/// Granularidade temporal suportada nas séries temporais de consumo de LLM (ADR-0045).
/// </summary>
public enum LlmUsageTimeGranularity
{
  /// <summary>
  /// Agregação por hora UTC.
  /// </summary>
  Hour = 1,

  /// <summary>
  /// Agregação por dia UTC.
  /// </summary>
  Day = 2
}

/// <summary>
/// Retrato agregado de custos, tokens, desfechos e latências de LLM em uma janela temporal.
/// </summary>
/// <param name="TotalRequests">Total de requisições registradas na janela.</param>
/// <param name="TotalEstimatedCostUsd">Custo estimado acumulado em USD.</param>
/// <param name="InputTokens">Total de tokens de entrada.</param>
/// <param name="OutputTokens">Total de tokens de saída.</param>
/// <param name="EmbeddingTokens">Total de tokens de embeddings.</param>
/// <param name="TotalTokens">Total consolidado de tokens.</param>
/// <param name="RequestsByOutcome">Contagem de requisições agrupada por código canônico de desfecho.</param>
/// <param name="AnomalyEventCount">Quantidade de eventos que possuem <c>AnomalyFlags</c> preenchido.</param>
/// <param name="AvgRetrievalMs">Latência média de retrieval em milissegundos.</param>
/// <param name="P95RetrievalMs">Percentil 95 da latência de retrieval em milissegundos.</param>
/// <param name="AvgTtftMs">Tempo médio até o primeiro token em milissegundos (quando houver amostras).</param>
/// <param name="P95TtftMs">Percentil 95 do tempo até o primeiro token em milissegundos (quando houver amostras).</param>
public sealed record LlmUsageOverviewSnapshot(
  int TotalRequests,
  decimal TotalEstimatedCostUsd,
  long InputTokens,
  long OutputTokens,
  long EmbeddingTokens,
  long TotalTokens,
  IReadOnlyDictionary<string, int> RequestsByOutcome,
  int AnomalyEventCount,
  double AvgRetrievalMs,
  double P95RetrievalMs,
  double? AvgTtftMs,
  double? P95TtftMs);

/// <summary>
/// Ponto agregado de uma série temporal de consumo de LLM.
/// </summary>
/// <param name="BucketStartUtc">Início do intervalo (hora ou dia UTC).</param>
/// <param name="RequestCount">Total de requisições no intervalo.</param>
/// <param name="CompletedCount">Requisições com desfecho <c>completed</c> no intervalo.</param>
/// <param name="ErrorCount">Requisições com erro de provedor ou bloqueio de injeção no intervalo.</param>
/// <param name="TotalTokens">Total de tokens consumidos no intervalo.</param>
/// <param name="EstimatedCostUsd">Custo estimado em USD no intervalo.</param>
public sealed record LlmUsageTimeseriesPoint(
  DateTimeOffset BucketStartUtc,
  int RequestCount,
  int CompletedCount,
  int ErrorCount,
  long TotalTokens,
  decimal EstimatedCostUsd);

/// <summary>
/// Agregação de consumo e custo agrupada por provedor e modelos de chat/embedding.
/// </summary>
/// <param name="Provider">Provedor de IA utilizado (ou nulo quando bloqueado antes da chamada).</param>
/// <param name="ChatModel">Modelo de geração utilizado.</param>
/// <param name="EmbeddingModel">Modelo de embeddings utilizado.</param>
/// <param name="RequestCount">Total de requisições do grupo.</param>
/// <param name="CompletedCount">Requisições concluídas com sucesso no grupo.</param>
/// <param name="ErrorCount">Requisições com desfecho <c>provider_error</c> no grupo.</param>
/// <param name="InputTokens">Total de tokens de entrada.</param>
/// <param name="OutputTokens">Total de tokens de saída.</param>
/// <param name="EmbeddingTokens">Total de tokens de embeddings.</param>
/// <param name="TotalTokens">Total consolidado de tokens.</param>
/// <param name="EstimatedCostUsd">Custo estimado acumulado em USD.</param>
/// <param name="AvgTotalMs">Duração média total das requisições do grupo em milissegundos.</param>
public sealed record LlmUsageModelBreakdownRow(
  string? Provider,
  string? ChatModel,
  string? EmbeddingModel,
  int RequestCount,
  int CompletedCount,
  int ErrorCount,
  long InputTokens,
  long OutputTokens,
  long EmbeddingTokens,
  long TotalTokens,
  decimal EstimatedCostUsd,
  double AvgTotalMs);

/// <summary>
/// Linha agregada do ranking de maiores consumidores de LLM no período.
/// </summary>
/// <param name="UserId">Identificador do usuário.</param>
/// <param name="PeriodRequestCount">Total de requisições na janela consultada.</param>
/// <param name="PeriodMessageCount">Total de mensagens contabilizadas para cota (<c>completed</c> ou <c>abstention</c>) na janela.</param>
/// <param name="PeriodTotalTokens">Total de tokens consumidos na janela consultada.</param>
/// <param name="PeriodEstimatedCostUsd">Custo estimado em USD na janela consultada.</param>
/// <param name="CurrentMonthTokensUsed">Tokens contabilizados para cota no mês UTC atual.</param>
/// <param name="ActiveMonthlyTokenQuotaOverride">Override ativo de cota mensal de tokens, ou <c>null</c> quando vigente o padrão global.</param>
public sealed record LlmUsageTopUserRow(
  Guid UserId,
  int PeriodRequestCount,
  int PeriodMessageCount,
  long PeriodTotalTokens,
  decimal PeriodEstimatedCostUsd,
  long CurrentMonthTokensUsed,
  long? ActiveMonthlyTokenQuotaOverride);

/// <summary>
/// Evento anômalo ou de falha/segurança retornado pelo ledger <c>assistant.LlmUsageEvents</c>.
/// </summary>
/// <param name="Id">Identificador único do evento.</param>
/// <param name="OccurredAtUtc">Instante UTC de ocorrência.</param>
/// <param name="UserId">Identificador do usuário associado.</param>
/// <param name="SessionId">Identificador opcional da sessão.</param>
/// <param name="Provider">Provedor de IA utilizado.</param>
/// <param name="ChatModel">Modelo de chat utilizado.</param>
/// <param name="TotalTokens">Total de tokens da requisição.</param>
/// <param name="EstimatedCostUsd">Custo estimado em USD.</param>
/// <param name="RetrievalMs">Latência de retrieval em milissegundos.</param>
/// <param name="TtftMs">Tempo até o primeiro token em milissegundos.</param>
/// <param name="TotalMs">Tempo total em milissegundos.</param>
/// <param name="Outcome">Desfecho canônico do evento.</param>
/// <param name="AnomalyFlags">Flags de anomalia separadas por vírgula.</param>
/// <param name="ErrorCode">Código técnico do erro ou bloqueio.</param>
public sealed record LlmUsageAnomalyItem(
  Guid Id,
  DateTimeOffset OccurredAtUtc,
  Guid UserId,
  Guid? SessionId,
  string? Provider,
  string? ChatModel,
  int TotalTokens,
  decimal EstimatedCostUsd,
  double RetrievalMs,
  double? TtftMs,
  double TotalMs,
  string Outcome,
  string? AnomalyFlags,
  string? ErrorCode);

/// <summary>
/// Página paginada de eventos de anomalias, erros de provedor e bloqueios de segurança.
/// </summary>
/// <param name="Items">Eventos da página atual.</param>
/// <param name="Page">Número da página (base 1).</param>
/// <param name="PageSize">Quantidade de itens por página.</param>
/// <param name="TotalCount">Total de eventos que atendem aos filtros.</param>
public sealed record LlmUsageAnomalyPage(
  IReadOnlyList<LlmUsageAnomalyItem> Items,
  int Page,
  int PageSize,
  int TotalCount);

/// <summary>
/// Projeção plana de um evento do ledger para exportação financeira em streaming CSV (sem texto de conversas).
/// </summary>
/// <param name="Id">Identificador do evento.</param>
/// <param name="OccurredAtUtc">Instante UTC de ocorrência.</param>
/// <param name="UserId">Identificador do usuário.</param>
/// <param name="SessionId">Identificador opcional da sessão.</param>
/// <param name="Provider">Provedor de IA.</param>
/// <param name="ChatModel">Modelo de chat.</param>
/// <param name="EmbeddingModel">Modelo de embeddings.</param>
/// <param name="InputTokens">Tokens de entrada.</param>
/// <param name="OutputTokens">Tokens de saída.</param>
/// <param name="EmbeddingTokens">Tokens de embeddings.</param>
/// <param name="TotalTokens">Total de tokens.</param>
/// <param name="EstimatedCostUsd">Custo estimado em USD.</param>
/// <param name="RetrievalMs">Latência de retrieval (ms).</param>
/// <param name="TtftMs">Tempo até o primeiro token (ms).</param>
/// <param name="TotalMs">Duração total (ms).</param>
/// <param name="HitsCount">Quantidade de trechos recuperados.</param>
/// <param name="Outcome">Desfecho canônico.</param>
/// <param name="AnomalyFlags">Flags de anomalia.</param>
/// <param name="ErrorCode">Código de erro.</param>
public sealed record LlmUsageExportRow(
  Guid Id,
  DateTimeOffset OccurredAtUtc,
  Guid UserId,
  Guid? SessionId,
  string? Provider,
  string? ChatModel,
  string? EmbeddingModel,
  int InputTokens,
  int OutputTokens,
  int EmbeddingTokens,
  int TotalTokens,
  decimal EstimatedCostUsd,
  double RetrievalMs,
  double? TtftMs,
  double TotalMs,
  int HitsCount,
  string Outcome,
  string? AnomalyFlags,
  string? ErrorCode);

/// <summary>
/// Repositório somente leitura para consultas analíticas agregadas e exportação em streaming sobre <c>assistant.LlmUsageEvents</c> (ADR-0045).
/// </summary>
public interface ILlmUsageAnalyticsRepository
{
  /// <summary>
  /// Obtém visão consolidada de custos, tokens, desfechos e latências (incluindo p95) na janela informada.
  /// </summary>
  Task<Result<LlmUsageOverviewSnapshot>> GetOverviewAsync(
    DateTimeOffset fromUtc,
    DateTimeOffset toUtc,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Obtém série temporal de volume, tokens e custos agrupada por hora ou dia UTC.
  /// </summary>
  Task<Result<IReadOnlyList<LlmUsageTimeseriesPoint>>> GetTimeseriesAsync(
    DateTimeOffset fromUtc,
    DateTimeOffset toUtc,
    LlmUsageTimeGranularity granularity,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Obtém quebra de consumo e custos por provedor, modelo de chat e modelo de embeddings.
  /// </summary>
  Task<Result<IReadOnlyList<LlmUsageModelBreakdownRow>>> GetByModelAsync(
    DateTimeOffset fromUtc,
    DateTimeOffset toUtc,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Obtém os maiores consumidores no período acompanhados do consumo mensal vigente e eventuais overrides de cota.
  /// </summary>
  Task<Result<IReadOnlyList<LlmUsageTopUserRow>>> GetTopUsersAsync(
    DateTimeOffset fromUtc,
    DateTimeOffset toUtc,
    DateTimeOffset currentMonthStartUtc,
    DateTimeOffset nowUtc,
    int limit,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Lista paginadamente eventos com anomalias, falhas de provedor ou bloqueios de prompt injection.
  /// </summary>
  Task<Result<LlmUsageAnomalyPage>> GetAnomaliesAsync(
    DateTimeOffset fromUtc,
    DateTimeOffset toUtc,
    string? outcome,
    string? anomalyFlag,
    Guid? userId,
    int page,
    int pageSize,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Transmite sob demanda os eventos do ledger na janela informada para geração de CSV sem materialização em memória.
  /// </summary>
  IAsyncEnumerable<LlmUsageExportRow> StreamExportRowsAsync(
    DateTimeOffset fromUtc,
    DateTimeOffset toUtc,
    CancellationToken cancellationToken = default);
}
