namespace Liturg.Modules.Assistant.Infrastructure.Persistence;

/// <summary>
/// Entidade de persistência EF Core append-only para o ledger <c>assistant.LlmUsageEvents</c> (ADR-0043).
/// Desacoplada da tabela <c>assistant.chat_sessions</c> (sem chave estrangeira nem exclusão em cascata).
/// </summary>
public sealed class LlmUsageEventEntity
{
  /// <summary>
  /// Identificador único do evento.
  /// </summary>
  public Guid Id { get; set; }

  /// <summary>
  /// Instante UTC em que o evento ocorreu.
  /// </summary>
  public DateTimeOffset OccurredAtUtc { get; set; }

  /// <summary>
  /// Identificador do usuário associado à requisição.
  /// </summary>
  public Guid UserId { get; set; }

  /// <summary>
  /// Identificador opcional da sessão conversacional (sem FK em cascata).
  /// </summary>
  public Guid? SessionId { get; set; }

  /// <summary>
  /// Provedor de IA utilizado.
  /// </summary>
  public string? Provider { get; set; }

  /// <summary>
  /// Modelo de chat utilizado.
  /// </summary>
  public string? ChatModel { get; set; }

  /// <summary>
  /// Modelo de embeddings utilizado.
  /// </summary>
  public string? EmbeddingModel { get; set; }

  /// <summary>
  /// Tokens de entrada enviados ao modelo gerador.
  /// </summary>
  public int InputTokens { get; set; }

  /// <summary>
  /// Tokens de saída gerados pelo modelo.
  /// </summary>
  public int OutputTokens { get; set; }

  /// <summary>
  /// Tokens consumidos na geração de embeddings da consulta.
  /// </summary>
  public int EmbeddingTokens { get; set; }

  /// <summary>
  /// Total consolidado de tokens da requisição.
  /// </summary>
  public int TotalTokens { get; set; }

  /// <summary>
  /// Custo estimado em USD (precisão decimal 18,6).
  /// </summary>
  public decimal EstimatedCostUsd { get; set; }

  /// <summary>
  /// Latência da etapa de busca híbrida (retrieval) em milissegundos.
  /// </summary>
  public double RetrievalMs { get; set; }

  /// <summary>
  /// Tempo até o primeiro token (TTFT) em milissegundos, quando houve geração.
  /// </summary>
  public double? TtftMs { get; set; }

  /// <summary>
  /// Tempo total de execução da requisição em milissegundos.
  /// </summary>
  public double TotalMs { get; set; }

  /// <summary>
  /// Quantidade de trechos oficiais recuperados pela busca híbrida.
  /// </summary>
  public int HitsCount { get; set; }

  /// <summary>
  /// Desfecho canônico (<c>completed</c>, <c>abstention</c>, <c>rejected_injection</c>, <c>rejected_quota</c>, <c>rejected_subscription</c>, <c>provider_error</c>, <c>cancelled</c>).
  /// </summary>
  public string Outcome { get; set; } = string.Empty;

  /// <summary>
  /// Códigos de anomalias detectadas separados por vírgula ou nulo.
  /// </summary>
  public string? AnomalyFlags { get; set; }

  /// <summary>
  /// Código técnico de erro ou bloqueio quando aplicável.
  /// </summary>
  public string? ErrorCode { get; set; }
}
