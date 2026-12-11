using Liturg.Modules.Assistant.Application.Observability;
using Microsoft.Extensions.Logging;

namespace Liturg.Modules.Assistant.Infrastructure.Observability;

/// <summary>
/// Implementação estruturada de <see cref="IAssistantObservabilityLogger"/> sobre <see cref="ILogger"/> com <c>[LoggerMessage]</c> (ADR-0040).
/// Nunca registra texto integral de perguntas, respostas ou credenciais.
/// </summary>
public sealed partial class StructuredAssistantObservabilityLogger(
  ILogger<StructuredAssistantObservabilityLogger> logger) : IAssistantObservabilityLogger
{
  /// <inheritdoc />
  public void LogRequestCompleted(
    Guid userId,
    Guid sessionId,
    string outcome,
    double retrievalMs,
    double? ttftMs,
    double totalMs,
    int hitsCount,
    int inputTokens,
    int outputTokens,
    int totalTokens,
    decimal estimatedCostUsd) =>
    LogRequestCompletedCore(
      logger,
      userId,
      sessionId,
      outcome,
      Math.Round(retrievalMs, 2),
      ttftMs.HasValue ? Math.Round(ttftMs.Value, 2) : -1,
      Math.Round(totalMs, 2),
      hitsCount,
      inputTokens,
      outputTokens,
      totalTokens,
      estimatedCostUsd);

  /// <inheritdoc />
  public void LogGuardrailBlocked(Guid userId, Guid sessionId, string reason) =>
    LogGuardrailBlockedCore(logger, userId, sessionId, reason);

  /// <inheritdoc />
  public void LogAnomalyDetected(
    Guid userId,
    Guid sessionId,
    string anomalyKind,
    int dailyMessagesAfterRequest,
    long monthlyTokensAfterRequest,
    decimal estimatedCostUsd) =>
    LogAnomalyDetectedCore(
      logger,
      userId,
      sessionId,
      anomalyKind,
      dailyMessagesAfterRequest,
      monthlyTokensAfterRequest,
      estimatedCostUsd);

  /// <inheritdoc />
  public void LogProviderFailure(
    Guid userId,
    Guid sessionId,
    string stage,
    string errorCode,
    string? failureDetail = null) =>
    LogProviderFailureCore(
      logger,
      userId,
      sessionId,
      stage,
      errorCode,
      string.IsNullOrWhiteSpace(failureDetail) ? "none" : failureDetail);

  [LoggerMessage(
    EventId = 5001,
    Level = LogLevel.Information,
    Message = "Assistant request finished: UserId={UserId} SessionId={SessionId} Outcome={Outcome} RetrievalMs={RetrievalMs} TtftMs={TtftMs} TotalMs={TotalMs} Hits={HitsCount} InputTokens={InputTokens} OutputTokens={OutputTokens} TotalTokens={TotalTokens} EstimatedCostUsd={EstimatedCostUsd}")]
  private static partial void LogRequestCompletedCore(
    ILogger logger,
    Guid userId,
    Guid sessionId,
    string outcome,
    double retrievalMs,
    double ttftMs,
    double totalMs,
    int hitsCount,
    int inputTokens,
    int outputTokens,
    int totalTokens,
    decimal estimatedCostUsd);

  [LoggerMessage(
    EventId = 5002,
    Level = LogLevel.Warning,
    Message = "Assistant guardrail blocked request: UserId={UserId} SessionId={SessionId} Reason={Reason}")]
  private static partial void LogGuardrailBlockedCore(
    ILogger logger,
    Guid userId,
    Guid sessionId,
    string reason);

  [LoggerMessage(
    EventId = 5003,
    Level = LogLevel.Warning,
    Message = "Assistant usage anomaly detected: UserId={UserId} SessionId={SessionId} AnomalyKind={AnomalyKind} DailyMessages={DailyMessages} MonthlyTokens={MonthlyTokens} EstimatedCostUsd={EstimatedCostUsd}")]
  private static partial void LogAnomalyDetectedCore(
    ILogger logger,
    Guid userId,
    Guid sessionId,
    string anomalyKind,
    int dailyMessages,
    long monthlyTokens,
    decimal estimatedCostUsd);

  [LoggerMessage(
    EventId = 5004,
    Level = LogLevel.Error,
    Message = "Assistant AI provider failure: UserId={UserId} SessionId={SessionId} Stage={Stage} ErrorCode={ErrorCode} Detail={FailureDetail}")]
  private static partial void LogProviderFailureCore(
    ILogger logger,
    Guid userId,
    Guid sessionId,
    string stage,
    string errorCode,
    string failureDetail);
}
