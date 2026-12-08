namespace Liturg.Modules.Assistant.Application.Options;

/// <summary>
/// Configurações tipadas para o provedor de IA, modelos e parâmetros de recuperação do módulo Assistant (ADRs 0032 e 0033).
/// </summary>
public sealed class AssistantAiOptions
{
  /// <summary>
  /// Nome da seção de configuração onde estas opções são vinculadas no host.
  /// </summary>
  public const string SectionName = "Assistant:Ai";

  /// <summary>
  /// Identificador do provedor de IA configurado via ambiente (mantido agnóstico pelo contrato Microsoft.Extensions.AI).
  /// </summary>
  public string Provider { get; init; } = string.Empty;

  /// <summary>
  /// Nome do modelo de linguagem utilizado para geração de respostas conversacionais.
  /// </summary>
  public string ChatModel { get; init; } = string.Empty;

  /// <summary>
  /// Nome do modelo utilizado para geração de vetores de embedding da Bíblia e do Catecismo.
  /// </summary>
  public string EmbeddingModel { get; init; } = string.Empty;

  /// <summary>
  /// Dimensão padrão dos vetores de embedding armazenados no SQL Server (ADR-0033).
  /// </summary>
  public int EmbeddingDimensions { get; init; } = 1536;

  /// <summary>
  /// Limiar mínimo de similaridade de cosseno exigido para aceitar um trecho recuperado no modo fail-closed.
  /// </summary>
  public double MinimumSimilarityThreshold { get; init; } = 0.72;
}

