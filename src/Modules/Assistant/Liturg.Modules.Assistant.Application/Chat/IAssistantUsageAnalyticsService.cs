using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Application.Chat;

/// <summary>
/// Visão consolidada de custos, tokens, desfechos, guardrails e latências do Assistente de IA (ADR-0045).
/// </summary>
/// <param name="FromUtc">Início efetivo da janela consultada em UTC.</param>
/// <param name="ToUtc">Fim efetivo da janela consultada em UTC.</param>
/// <param name="TotalRequests">Total de requisições registradas na janela.</param>
/// <param name="TotalEstimatedCostUsd">Custo estimado acumulado em USD.</param>
/// <param name="InputTokens">Total de tokens de entrada.</param>
/// <param name="OutputTokens">Total de tokens de saída.</param>
/// <param name="EmbeddingTokens">Total de tokens de embeddings.</param>
/// <param name="TotalTokens">Total consolidado de tokens.</param>
/// <param name="RequestsByOutcome">Distribuição de requisições por código de desfecho.</param>
/// <param name="AbstentionCount">Quantidade de abstenções determinísticas (<c>abstention</c>).</param>
/// <param name="AbstentionRate">Proporção de abstenções sobre atendimentos concluídos (<c>completed + abstention</c>), entre 0 e 1.</param>
/// <param name="PromptInjectionBlockedCount">Quantidade de bloqueios por <c>rejected_injection</c>.</param>
/// <param name="ProviderErrorCount">Quantidade de falhas técnicas de provedor (<c>provider_error</c>).</param>
/// <param name="AnomalyEventCount">Quantidade de eventos com sinalizadores de anomalia.</param>
/// <param name="AvgRetrievalMs">Latência média de retrieval em milissegundos.</param>
/// <param name="P95RetrievalMs">Percentil 95 da latência de retrieval em milissegundos.</param>
/// <param name="AvgTtftMs">Tempo médio até o primeiro token em milissegundos.</param>
/// <param name="P95TtftMs">Percentil 95 do tempo até o primeiro token em milissegundos.</param>
public sealed record LlmUsageOverviewDto(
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
/// Ponto de série temporal de volume, tokens e custos de LLM.
/// </summary>
/// <param name="BucketStartUtc">Instante UTC de início do bucket.</param>
/// <param name="RequestCount">Total de requisições no bucket.</param>
/// <param name="CompletedCount">Requisições concluídas com sucesso no bucket.</param>
/// <param name="ErrorCount">Requisições com falha de provedor ou bloqueio de injeção no bucket.</param>
/// <param name="TotalTokens">Total de tokens consumidos no bucket.</param>
/// <param name="EstimatedCostUsd">Custo estimado em USD no bucket.</param>
public sealed record LlmUsageTimeseriesBucketDto(
  DateTimeOffset BucketStartUtc,
  int RequestCount,
  int CompletedCount,
  int ErrorCount,
  long TotalTokens,
  decimal EstimatedCostUsd);

/// <summary>
/// Série temporal de consumo e custos de LLM para gráficos do Backoffice.
/// </summary>
/// <param name="FromUtc">Início efetivo da janela em UTC.</param>
/// <param name="ToUtc">Fim efetivo da janela em UTC.</param>
/// <param name="Granularity">Granularidade aplicada (<c>hour</c> ou <c>day</c>).</param>
/// <param name="Buckets">Pontos cronológicos da série.</param>
public sealed record LlmUsageTimeseriesDto(
  DateTimeOffset FromUtc,
  DateTimeOffset ToUtc,
  string Granularity,
  IReadOnlyList<LlmUsageTimeseriesBucketDto> Buckets);

/// <summary>
/// Quebra de consumo e custos por combinação de provedor e modelos.
/// </summary>
/// <param name="Provider">Provedor de IA.</param>
/// <param name="ChatModel">Modelo de geração de texto.</param>
/// <param name="EmbeddingModel">Modelo de embeddings.</param>
/// <param name="RequestCount">Total de requisições.</param>
/// <param name="CompletedCount">Requisições concluídas.</param>
/// <param name="ErrorCount">Requisições com falha de provedor.</param>
/// <param name="InputTokens">Tokens de entrada.</param>
/// <param name="OutputTokens">Tokens de saída.</param>
/// <param name="EmbeddingTokens">Tokens de embeddings.</param>
/// <param name="TotalTokens">Total de tokens.</param>
/// <param name="EstimatedCostUsd">Custo estimado em USD.</param>
/// <param name="AvgTotalMs">Duração média total em milissegundos.</param>
public sealed record LlmUsageByModelItemDto(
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
/// Resultado da agregação de consumo por provedor e modelos.
/// </summary>
/// <param name="FromUtc">Início efetivo da janela em UTC.</param>
/// <param name="ToUtc">Fim efetivo da janela em UTC.</param>
/// <param name="Items">Linhas ordenadas por custo decrescente.</param>
public sealed record LlmUsageByModelDto(
  DateTimeOffset FromUtc,
  DateTimeOffset ToUtc,
  IReadOnlyList<LlmUsageByModelItemDto> Items);

/// <summary>
/// Item do ranking de maiores consumidores de LLM com status da cota mensal efetiva.
/// </summary>
/// <param name="UserId">Identificador do usuário.</param>
/// <param name="PeriodRequestCount">Requisições totais na janela.</param>
/// <param name="PeriodMessageCount">Mensagens contabilizadas para cota na janela.</param>
/// <param name="PeriodTotalTokens">Tokens totais na janela.</param>
/// <param name="PeriodEstimatedCostUsd">Custo estimado em USD na janela.</param>
/// <param name="CurrentMonthTokensUsed">Tokens contabilizados para cota no mês UTC atual.</param>
/// <param name="EffectiveMonthlyTokenQuota">Cota mensal efetiva de tokens (considerando override ativo).</param>
/// <param name="MonthlyQuotaUsagePercent">Percentual utilizado da cota mensal efetiva (0 a 100+).</param>
public sealed record LlmUsageTopUserItemDto(
  Guid UserId,
  int PeriodRequestCount,
  int PeriodMessageCount,
  long PeriodTotalTokens,
  decimal PeriodEstimatedCostUsd,
  long CurrentMonthTokensUsed,
  long EffectiveMonthlyTokenQuota,
  double MonthlyQuotaUsagePercent);

/// <summary>
/// Resultado do ranking de maiores consumidores de LLM.
/// </summary>
/// <param name="FromUtc">Início efetivo da janela em UTC.</param>
/// <param name="ToUtc">Fim efetivo da janela em UTC.</param>
/// <param name="Limit">Limite máximo solicitado.</param>
/// <param name="Items">Usuários ordenados por custo decrescente.</param>
public sealed record LlmUsageTopUsersDto(
  DateTimeOffset FromUtc,
  DateTimeOffset ToUtc,
  int Limit,
  IReadOnlyList<LlmUsageTopUserItemDto> Items);

/// <summary>
/// Item de evento anômalo, erro de provedor ou bloqueio de segurança.
/// </summary>
/// <param name="Id">Identificador do evento.</param>
/// <param name="OccurredAtUtc">Instante UTC de ocorrência.</param>
/// <param name="UserId">Identificador do usuário.</param>
/// <param name="SessionId">Identificador opcional da sessão.</param>
/// <param name="Provider">Provedor de IA.</param>
/// <param name="ChatModel">Modelo de chat.</param>
/// <param name="TotalTokens">Total de tokens.</param>
/// <param name="EstimatedCostUsd">Custo estimado em USD.</param>
/// <param name="RetrievalMs">Latência de retrieval (ms).</param>
/// <param name="TtftMs">Tempo até o primeiro token (ms).</param>
/// <param name="TotalMs">Tempo total (ms).</param>
/// <param name="Outcome">Desfecho canônico.</param>
/// <param name="AnomalyFlags">Flags de anomalia.</param>
/// <param name="ErrorCode">Código de erro.</param>
public sealed record LlmUsageAnomalyItemDto(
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
/// Página paginada de anomalias, falhas de provedor e bloqueios de segurança.
/// </summary>
/// <param name="FromUtc">Início efetivo da janela em UTC.</param>
/// <param name="ToUtc">Fim efetivo da janela em UTC.</param>
/// <param name="Items">Eventos da página atual.</param>
/// <param name="Page">Página retornada (base 1).</param>
/// <param name="PageSize">Tamanho de página aplicado.</param>
/// <param name="TotalCount">Total geral de eventos que atendem aos critérios.</param>
public sealed record LlmUsageAnomaliesPageDto(
  DateTimeOffset FromUtc,
  DateTimeOffset ToUtc,
  IReadOnlyList<LlmUsageAnomalyItemDto> Items,
  int Page,
  int PageSize,
  int TotalCount);

/// <summary>
/// Linha de evento do ledger para exportação financeira em streaming CSV.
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
/// <param name="TotalMs">Tempo total (ms).</param>
/// <param name="HitsCount">Trechos recuperados.</param>
/// <param name="Outcome">Desfecho canônico.</param>
/// <param name="AnomalyFlags">Flags de anomalia.</param>
/// <param name="ErrorCode">Código de erro.</param>
public sealed record LlmUsageExportRowDto(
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
/// Janela temporal validada para consultas analíticas e exportação CSV.
/// </summary>
/// <param name="FromUtc">Início efetivo em UTC.</param>
/// <param name="ToUtc">Fim efetivo em UTC.</param>
public sealed record LlmUsageQueryWindow(DateTimeOffset FromUtc, DateTimeOffset ToUtc);

/// <summary>
/// Contrato público da camada Application do módulo Assistant para consultas analíticas de consumo, custos e anomalias de LLM pelo Backoffice (ADR-0041 e ADR-0045).
/// </summary>
public interface IAssistantUsageAnalyticsService
{
  /// <summary>
  /// Obtém visão consolidada de custos, tokens, desfechos, taxa de abstenção, bloqueios e latências p95.
  /// </summary>
  Task<Result<LlmUsageOverviewDto>> GetOverviewAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Obtém série temporal agregada por hora ou dia UTC.
  /// </summary>
  Task<Result<LlmUsageTimeseriesDto>> GetTimeseriesAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    string? granularity,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Obtém quebra de consumo e custo por provedor e modelos de chat/embedding.
  /// </summary>
  Task<Result<LlmUsageByModelDto>> GetByModelAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Obtém o ranking dos maiores consumidores no período com percentual da cota mensal efetiva.
  /// </summary>
  Task<Result<LlmUsageTopUsersDto>> GetTopUsersAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    int? limit,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Lista paginadamente eventos com anomalias, falhas de provedor ou bloqueios de prompt injection.
  /// </summary>
  Task<Result<LlmUsageAnomaliesPageDto>> GetAnomaliesAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    string? outcome = null,
    string? anomalyFlag = null,
    Guid? userId = null,
    int page = 1,
    int pageSize = 50,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Valida e resolve a janela temporal para exportação CSV antes do início do streaming HTTP.
  /// </summary>
  Result<LlmUsageQueryWindow> ValidateExportWindow(DateTimeOffset? fromUtc, DateTimeOffset? toUtc);

  /// <summary>
  /// Transmite sob demanda os eventos do ledger na janela já validada para exportação CSV.
  /// </summary>
  IAsyncEnumerable<LlmUsageExportRowDto> StreamExportRowsAsync(
    DateTimeOffset fromUtc,
    DateTimeOffset toUtc,
    CancellationToken cancellationToken = default);
}
