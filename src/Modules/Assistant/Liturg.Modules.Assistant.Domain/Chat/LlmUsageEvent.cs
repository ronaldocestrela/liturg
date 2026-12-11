using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Domain.Chat;

/// <summary>
/// Códigos canônicos de desfecho registrados no ledger imutável <c>assistant.LlmUsageEvents</c> (ADR-0043).
/// </summary>
public static class LlmUsageOutcomes
{
  /// <summary>
  /// Resposta gerada, verificada e persistida com sucesso.
  /// </summary>
  public const string Completed = "completed";

  /// <summary>
  /// Abstenção determinística (fail-closed) por ausência de trechos oficiais suficientes.
  /// </summary>
  public const string Abstention = "abstention";

  /// <summary>
  /// Requisição bloqueada antes da IA pela guarda determinística contra prompt injection.
  /// </summary>
  public const string RejectedInjection = "rejected_injection";

  /// <summary>
  /// Requisição bloqueada por esgotamento da cota diária de mensagens ou mensal de tokens.
  /// </summary>
  public const string RejectedQuota = "rejected_quota";

  /// <summary>
  /// Requisição bloqueada por ausência de assinatura ativa.
  /// </summary>
  public const string RejectedSubscription = "rejected_subscription";

  /// <summary>
  /// Falha técnica no provedor de embeddings, chat ou persistência.
  /// </summary>
  public const string ProviderError = "provider_error";

  /// <summary>
  /// Requisição cancelada cooperativamente pelo cliente durante o streaming.
  /// </summary>
  public const string Cancelled = "cancelled";

  /// <summary>
  /// Conjunto de desfechos válidos aceitos no ledger.
  /// </summary>
  public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
  {
    Completed,
    Abstention,
    RejectedInjection,
    RejectedQuota,
    RejectedSubscription,
    ProviderError,
    Cancelled
  };

  /// <summary>
  /// Desfechos que contabilizam para a cota diária de mensagens e mensal de tokens do assinante.
  /// </summary>
  public static readonly string[] QuotaCountedOutcomes =
  [
    Completed,
    Abstention
  ];

  /// <summary>
  /// Verifica se o código de desfecho informado pertence ao conjunto canônico.
  /// </summary>
  /// <param name="outcome">Código de desfecho a validar.</param>
  /// <returns><c>true</c> quando o desfecho é reconhecido; caso contrário <c>false</c>.</returns>
  public static bool IsValid(string? outcome) =>
    !string.IsNullOrWhiteSpace(outcome) && All.Contains(outcome);

  /// <summary>
  /// Indica se o desfecho deve ser contabilizado nas cotas diária e mensal do assinante.
  /// </summary>
  /// <param name="outcome">Código de desfecho do evento.</param>
  /// <returns><c>true</c> para <c>completed</c> e <c>abstention</c>; <c>false</c> para rejeições, erros e cancelamentos.</returns>
  public static bool CountsTowardQuota(string? outcome) =>
    string.Equals(outcome, Completed, StringComparison.Ordinal)
    || string.Equals(outcome, Abstention, StringComparison.Ordinal);
}

/// <summary>
/// Evento imutável (append-only) de consumo, latência, custo e desfecho de uma requisição ao Assistente (ADR-0043).
/// </summary>
/// <param name="Id">Identificador único do evento.</param>
/// <param name="OccurredAtUtc">Instante UTC de registro do evento.</param>
/// <param name="UserId">Identificador do usuário que originou a requisição.</param>
/// <param name="SessionId">Identificador opcional da sessão conversacional (sem integridade referencial em cascata).</param>
/// <param name="Provider">Provedor de IA configurado na requisição.</param>
/// <param name="ChatModel">Modelo de geração de texto utilizado.</param>
/// <param name="EmbeddingModel">Modelo de embeddings utilizado.</param>
/// <param name="InputTokens">Tokens de entrada enviados ao modelo gerador.</param>
/// <param name="OutputTokens">Tokens de saída gerados pelo modelo.</param>
/// <param name="EmbeddingTokens">Tokens consumidos na geração de embeddings da consulta.</param>
/// <param name="TotalTokens">Total consolidado de tokens da requisição.</param>
/// <param name="EstimatedCostUsd">Custo estimado em USD arredondado em até 6 casas decimais.</param>
/// <param name="RetrievalMs">Tempo em milissegundos gasto na busca híbrida (retrieval).</param>
/// <param name="TtftMs">Tempo em milissegundos até o primeiro token (quando aplicável).</param>
/// <param name="TotalMs">Tempo total em milissegundos de execução da requisição.</param>
/// <param name="HitsCount">Quantidade de trechos oficiais recuperados.</param>
/// <param name="Outcome">Código canônico do desfecho (<see cref="LlmUsageOutcomes"/>).</param>
/// <param name="AnomalyFlags">Códigos de anomalia detectados separados por vírgula ou <c>null</c>.</param>
/// <param name="ErrorCode">Código técnico do erro ou bloqueio quando aplicável.</param>
public sealed record LlmUsageEvent(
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
  string? ErrorCode)
{
  /// <summary>
  /// Cria e valida um novo evento imutável de consumo de LLM para persistência no ledger.
  /// </summary>
  /// <param name="occurredAtUtc">Instante UTC de ocorrência.</param>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="sessionId">Identificador opcional da sessão (quando existente).</param>
  /// <param name="provider">Provedor de IA configurado.</param>
  /// <param name="chatModel">Modelo de chat configurado.</param>
  /// <param name="embeddingModel">Modelo de embedding configurado.</param>
  /// <param name="inputTokens">Tokens de entrada consumidos.</param>
  /// <param name="outputTokens">Tokens de saída consumidos.</param>
  /// <param name="embeddingTokens">Tokens de embedding consumidos.</param>
  /// <param name="totalTokens">Total de tokens consolidado.</param>
  /// <param name="estimatedCostUsd">Custo estimado em USD.</param>
  /// <param name="retrievalMs">Duração da etapa de retrieval em milissegundos.</param>
  /// <param name="ttftMs">Tempo até o primeiro token em milissegundos, quando houver geração.</param>
  /// <param name="totalMs">Duração total da requisição em milissegundos.</param>
  /// <param name="hitsCount">Quantidade de trechos oficiais recuperados.</param>
  /// <param name="outcome">Desfecho canônico (<see cref="LlmUsageOutcomes"/>).</param>
  /// <param name="anomalyFlags">Lista opcional de códigos de anomalia detectados.</param>
  /// <param name="errorCode">Código de erro opcional em falhas ou bloqueios.</param>
  /// <returns><see cref="Result{T}"/> com o evento validado ou erro de validação previsível.</returns>
  public static Result<LlmUsageEvent> Create(
    DateTimeOffset occurredAtUtc,
    Guid userId,
    Guid? sessionId,
    string? provider,
    string? chatModel,
    string? embeddingModel,
    int inputTokens,
    int outputTokens,
    int embeddingTokens,
    int totalTokens,
    decimal estimatedCostUsd,
    double retrievalMs,
    double? ttftMs,
    double totalMs,
    int hitsCount,
    string outcome,
    IReadOnlyList<string>? anomalyFlags = null,
    string? errorCode = null)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<LlmUsageEvent>(ChatErrors.InvalidUserId);
    }

    if (!LlmUsageOutcomes.IsValid(outcome)
        || inputTokens < 0
        || outputTokens < 0
        || embeddingTokens < 0
        || totalTokens < 0
        || estimatedCostUsd < 0m
        || retrievalMs < 0
        || (ttftMs.HasValue && ttftMs.Value < 0)
        || totalMs < 0
        || hitsCount < 0)
    {
      return Result.Failure<LlmUsageEvent>(ChatErrors.InvalidUsageEvent);
    }

    var normalizedSessionId = sessionId is { } sid && sid != Guid.Empty ? sid : (Guid?)null;
    var normalizedAnomalies = FormatAnomalyFlags(anomalyFlags);

    return Result.Success(
      new LlmUsageEvent(
        Id: Guid.NewGuid(),
        OccurredAtUtc: occurredAtUtc,
        UserId: userId,
        SessionId: normalizedSessionId,
        Provider: NormalizeOptional(provider, 64),
        ChatModel: NormalizeOptional(chatModel, 128),
        EmbeddingModel: NormalizeOptional(embeddingModel, 128),
        InputTokens: inputTokens,
        OutputTokens: outputTokens,
        EmbeddingTokens: embeddingTokens,
        TotalTokens: totalTokens,
        EstimatedCostUsd: Math.Round(estimatedCostUsd, 6, MidpointRounding.AwayFromZero),
        RetrievalMs: retrievalMs,
        TtftMs: ttftMs,
        TotalMs: totalMs,
        HitsCount: hitsCount,
        Outcome: outcome,
        AnomalyFlags: normalizedAnomalies,
        ErrorCode: NormalizeOptional(errorCode, 128)));
  }

  private static string? NormalizeOptional(string? value, int maxLength)
  {
    if (string.IsNullOrWhiteSpace(value))
    {
      return null;
    }

    var trimmed = value.Trim();
    return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
  }

  private static string? FormatAnomalyFlags(IReadOnlyList<string>? flags)
  {
    if (flags is null || flags.Count == 0)
    {
      return null;
    }

    var normalized = flags
      .Where(f => !string.IsNullOrWhiteSpace(f))
      .Select(f => f.Trim())
      .Distinct(StringComparer.Ordinal)
      .ToArray();

    if (normalized.Length == 0)
    {
      return null;
    }

    var joined = string.Join(',', normalized);
    return joined.Length <= 256 ? joined : joined[..256];
  }
}
