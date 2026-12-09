namespace Liturg.Backoffice.Contracts;

/// <summary>
/// Visão consolidada de custos, tokens, desfechos, guardrails e latências p95 do Assistente de IA.
/// </summary>
public sealed record AdminLlmOverviewModel(
  DateTimeOffset FromUtc,
  DateTimeOffset ToUtc,
  int TotalRequests,
  decimal TotalEstimatedCostUsd,
  long InputTokens,
  long OutputTokens,
  long EmbeddingTokens,
  long TotalTokens,
  IReadOnlyDictionary<string, int> RequestsByOutcome,
  int AbstentionCount,
  double AbstentionRate,
  int PromptInjectionBlockedCount,
  int ProviderErrorCount,
  int AnomalyEventCount,
  double AvgRetrievalMs,
  double P95RetrievalMs,
  double? AvgTtftMs,
  double? P95TtftMs);

/// <summary>
/// Ponto cronológico da série temporal de consumo de LLM.
/// </summary>
public sealed record AdminLlmTimeseriesBucketModel(
  DateTimeOffset BucketStartUtc,
  int RequestCount,
  int CompletedCount,
  int ErrorCount,
  long TotalTokens,
  decimal EstimatedCostUsd);

/// <summary>
/// Série temporal de consumo e custos de LLM.
/// </summary>
public sealed record AdminLlmTimeseriesModel(
  DateTimeOffset FromUtc,
  DateTimeOffset ToUtc,
  string Granularity,
  IReadOnlyList<AdminLlmTimeseriesBucketModel> Buckets);

/// <summary>
/// Item da quebra de consumo por provedor e modelos.
/// </summary>
public sealed record AdminLlmByModelItemModel(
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
/// Quebra de consumo por provedor e modelos de IA.
/// </summary>
public sealed record AdminLlmByModelModel(
  DateTimeOffset FromUtc,
  DateTimeOffset ToUtc,
  IReadOnlyList<AdminLlmByModelItemModel> Items);

/// <summary>
/// Item do ranking de maiores consumidores de LLM no Backoffice.
/// </summary>
public sealed record AdminLlmTopUserItemModel(
  Guid UserId,
  string? Email,
  string? DisplayName,
  int PeriodRequestCount,
  int PeriodMessageCount,
  long PeriodTotalTokens,
  decimal PeriodEstimatedCostUsd,
  long CurrentMonthTokensUsed,
  long EffectiveMonthlyTokenQuota,
  double MonthlyQuotaUsagePercent);

/// <summary>
/// Ranking de maiores consumidores de LLM.
/// </summary>
public sealed record AdminLlmTopUsersModel(
  DateTimeOffset FromUtc,
  DateTimeOffset ToUtc,
  int Limit,
  IReadOnlyList<AdminLlmTopUserItemModel> Items);

/// <summary>
/// Evento de anomalia, erro de provedor ou bloqueio de segurança do Assistente.
/// </summary>
public sealed record AdminLlmAnomalyItemModel(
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
/// Resposta paginada de anomalias, erros de provedor e bloqueios de segurança.
/// </summary>
public sealed record AdminLlmAnomaliesPageModel(
  DateTimeOffset FromUtc,
  DateTimeOffset ToUtc,
  IReadOnlyList<AdminLlmAnomalyItemModel> Items,
  int Page,
  int PageSize,
  int TotalCount);

/// <summary>
/// Arquivo CSV baixado do endpoint de exportação do ledger de LLM.
/// </summary>
/// <param name="FileName">Nome sugerido do arquivo CSV.</param>
/// <param name="ContentType">MIME type do conteúdo (<c>text/csv; charset=utf-8</c>).</param>
/// <param name="Content">Conteúdo binário UTF-8 do CSV.</param>
public sealed record BackofficeCsvExportFile(
  string FileName,
  string ContentType,
  byte[] Content);
