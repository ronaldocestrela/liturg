namespace Liturg.Modules.Assistant.Application.Observability;

/// <summary>
/// Porta de log estruturado sem PII para observabilidade operacional do módulo Assistant (ADR-0040).
/// </summary>
public interface IAssistantObservabilityLogger
{
  /// <summary>
  /// Registra o resumo estruturado de uma interação concluída (sem texto de pergunta ou dados pessoais).
  /// </summary>
  void LogRequestCompleted(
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
    decimal estimatedCostUsd);

  /// <summary>
  /// Registra um bloqueio disparado por guarda-corpos de segurança.
  /// </summary>
  void LogGuardrailBlocked(Guid userId, Guid sessionId, string reason);

  /// <summary>
  /// Registra um alerta de consumo ou custo anômalo por assinante.
  /// </summary>
  void LogAnomalyDetected(
    Guid userId,
    Guid sessionId,
    string anomalyKind,
    int dailyMessagesAfterRequest,
    long monthlyTokensAfterRequest,
    decimal estimatedCostUsd);

  /// <summary>
  /// Registra falha de integração externa com o provedor de embeddings ou chat.
  /// </summary>
  void LogProviderFailure(
    Guid userId,
    Guid sessionId,
    string stage,
    string errorCode,
    string? failureDetail = null);
}

/// <summary>
/// Implementação padrão nula de <see cref="IAssistantObservabilityLogger"/> usada em testes unitários ou hosts sem logging registrado.
/// </summary>
public sealed class NullAssistantObservabilityLogger : IAssistantObservabilityLogger
{
  /// <summary>
  /// Instância compartilhada sem estado.
  /// </summary>
  public static readonly NullAssistantObservabilityLogger Instance = new();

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
    decimal estimatedCostUsd)
  {
  }

  /// <inheritdoc />
  public void LogGuardrailBlocked(Guid userId, Guid sessionId, string reason)
  {
  }

  /// <inheritdoc />
  public void LogAnomalyDetected(
    Guid userId,
    Guid sessionId,
    string anomalyKind,
    int dailyMessagesAfterRequest,
    long monthlyTokensAfterRequest,
    decimal estimatedCostUsd)
  {
  }

  /// <inheritdoc />
  public void LogProviderFailure(
    Guid userId,
    Guid sessionId,
    string stage,
    string errorCode,
    string? failureDetail = null)
  {
  }
}
