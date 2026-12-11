namespace Liturg.Modules.Backoffice.Api;

/// <summary>
/// Contrato HTTP da visão consolidada de custos, tokens, desfechos, guardrails e latências p95 do Assistente de IA (ADR-0045).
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
/// <param name="AbstentionCount">Quantidade de abstenções determinísticas.</param>
/// <param name="AbstentionRate">Proporção de abstenções sobre atendimentos concluídos (0 a 1).</param>
/// <param name="PromptInjectionBlockedCount">Quantidade de bloqueios por prompt injection.</param>
/// <param name="ProviderErrorCount">Quantidade de erros de provedor.</param>
/// <param name="AnomalyEventCount">Quantidade de eventos sinalizados com anomalias.</param>
/// <param name="AvgRetrievalMs">Latência média de retrieval em milissegundos.</param>
/// <param name="P95RetrievalMs">Percentil 95 da latência de retrieval em milissegundos.</param>
/// <param name="AvgTtftMs">Tempo médio até o primeiro token em milissegundos.</param>
/// <param name="P95TtftMs">Percentil 95 do tempo até o primeiro token em milissegundos.</param>
public sealed record AdminLlmOverviewContract(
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
/// <param name="BucketStartUtc">Instante UTC de início do intervalo.</param>
/// <param name="RequestCount">Total de requisições no intervalo.</param>
/// <param name="CompletedCount">Requisições concluídas com sucesso no intervalo.</param>
/// <param name="ErrorCount">Requisições com erro de provedor ou bloqueio de injeção no intervalo.</param>
/// <param name="TotalTokens">Total de tokens consumidos no intervalo.</param>
/// <param name="EstimatedCostUsd">Custo estimado em USD no intervalo.</param>
public sealed record AdminLlmTimeseriesBucketContract(
  DateTimeOffset BucketStartUtc,
  int RequestCount,
  int CompletedCount,
  int ErrorCount,
  long TotalTokens,
  decimal EstimatedCostUsd);

/// <summary>
/// Contrato HTTP da série temporal de consumo e custos de LLM.
/// </summary>
/// <param name="FromUtc">Início efetivo da janela em UTC.</param>
/// <param name="ToUtc">Fim efetivo da janela em UTC.</param>
/// <param name="Granularity">Granularidade aplicada (<c>hour</c> ou <c>day</c>).</param>
/// <param name="Buckets">Pontos da série ordenados cronologicamente.</param>
public sealed record AdminLlmTimeseriesContract(
  DateTimeOffset FromUtc,
  DateTimeOffset ToUtc,
  string Granularity,
  IReadOnlyList<AdminLlmTimeseriesBucketContract> Buckets);

/// <summary>
/// Item da quebra de consumo por provedor e modelos.
/// </summary>
/// <param name="Provider">Provedor de IA.</param>
/// <param name="ChatModel">Modelo de chat.</param>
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
public sealed record AdminLlmByModelItemContract(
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
/// Contrato HTTP da quebra de consumo por provedor e modelos.
/// </summary>
/// <param name="FromUtc">Início efetivo da janela em UTC.</param>
/// <param name="ToUtc">Fim efetivo da janela em UTC.</param>
/// <param name="Items">Grupos ordenados por custo decrescente.</param>
public sealed record AdminLlmByModelContract(
  DateTimeOffset FromUtc,
  DateTimeOffset ToUtc,
  IReadOnlyList<AdminLlmByModelItemContract> Items);

/// <summary>
/// Item do ranking de maiores consumidores de LLM no Backoffice.
/// </summary>
/// <param name="UserId">Identificador do usuário.</param>
/// <param name="Email">E-mail da conta, quando disponível.</param>
/// <param name="DisplayName">Nome de exibição da conta, quando disponível.</param>
/// <param name="PeriodRequestCount">Requisições totais na janela.</param>
/// <param name="PeriodMessageCount">Mensagens contabilizadas para cota na janela.</param>
/// <param name="PeriodTotalTokens">Tokens consumidos na janela.</param>
/// <param name="PeriodEstimatedCostUsd">Custo estimado em USD na janela.</param>
/// <param name="CurrentMonthTokensUsed">Tokens contabilizados para cota no mês UTC atual.</param>
/// <param name="EffectiveMonthlyTokenQuota">Cota mensal efetiva de tokens (considerando override ativo).</param>
/// <param name="MonthlyQuotaUsagePercent">Percentual utilizado da cota mensal efetiva.</param>
public sealed record AdminLlmTopUserItemContract(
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
/// Contrato HTTP do ranking de maiores consumidores de LLM.
/// </summary>
/// <param name="FromUtc">Início efetivo da janela em UTC.</param>
/// <param name="ToUtc">Fim efetivo da janela em UTC.</param>
/// <param name="Limit">Limite máximo aplicado.</param>
/// <param name="Items">Usuários ordenados por custo decrescente.</param>
public sealed record AdminLlmTopUsersContract(
  DateTimeOffset FromUtc,
  DateTimeOffset ToUtc,
  int Limit,
  IReadOnlyList<AdminLlmTopUserItemContract> Items);

/// <summary>
/// Evento de anomalia, erro de provedor ou bloqueio de segurança do Assistente.
/// </summary>
/// <param name="Id">Identificador do evento.</param>
/// <param name="OccurredAtUtc">Instante UTC de ocorrência.</param>
/// <param name="UserId">Identificador do usuário.</param>
/// <param name="SessionId">Identificador opcional da sessão.</param>
/// <param name="Provider">Provedor de IA.</param>
/// <param name="ChatModel">Modelo de chat.</param>
/// <param name="TotalTokens">Total de tokens.</param>
/// <param name="EstimatedCostUsd">Custo estimado em USD.</param>
/// <param name="RetrievalMs">Latência de retrieval em ms.</param>
/// <param name="TtftMs">Tempo até o primeiro token em ms.</param>
/// <param name="TotalMs">Duração total em ms.</param>
/// <param name="Outcome">Desfecho canônico.</param>
/// <param name="AnomalyFlags">Flags de anomalia.</param>
/// <param name="ErrorCode">Código de erro.</param>
public sealed record AdminLlmAnomalyItemContract(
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
/// Contrato HTTP paginado de anomalias, erros de provedor e bloqueios de segurança.
/// </summary>
/// <param name="FromUtc">Início efetivo da janela em UTC.</param>
/// <param name="ToUtc">Fim efetivo da janela em UTC.</param>
/// <param name="Items">Eventos da página atual.</param>
/// <param name="Page">Página retornada (base 1).</param>
/// <param name="PageSize">Tamanho da página aplicada.</param>
/// <param name="TotalCount">Total geral de eventos que atendem aos filtros.</param>
public sealed record AdminLlmAnomaliesPageContract(
  DateTimeOffset FromUtc,
  DateTimeOffset ToUtc,
  IReadOnlyList<AdminLlmAnomalyItemContract> Items,
  int Page,
  int PageSize,
  int TotalCount);
