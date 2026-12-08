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

  /// <summary>
  /// URL base opcional para endpoints compatíveis com <c>/v1/embeddings</c> (OpenAI, Azure OpenAI, Gemini compat ou Ollama).
  /// </summary>
  public string EmbeddingBaseUrl { get; init; } = string.Empty;

  /// <summary>
  /// Chave de API opcional do provedor de embeddings, carregada exclusivamente via variáveis de ambiente ou <c>.env</c>.
  /// </summary>
  public string EmbeddingApiKey { get; init; } = string.Empty;

  /// <summary>
  /// Quantidade padrão de trechos retornados pela busca híbrida (<c>Top-K</c>).
  /// </summary>
  public int DefaultTopK { get; init; } = 6;

  /// <summary>
  /// Quantidade de chunks enviados por lote ao provedor de embeddings e gravados por transação na ingestão.
  /// </summary>
  public int IngestionBatchSize { get; init; } = 32;

  /// <summary>
  /// Tempo máximo em segundos para chamadas HTTP ao provedor externo de embeddings e chat.
  /// </summary>
  public int HttpTimeoutSeconds { get; init; } = 30;

  /// <summary>
  /// URL base opcional para endpoints compatíveis com <c>/v1/chat/completions</c>.
  /// Quando vazia, utiliza <see cref="EmbeddingBaseUrl"/> como fallback quando configurado.
  /// </summary>
  public string ChatBaseUrl { get; init; } = string.Empty;

  /// <summary>
  /// Chave de API opcional para o provedor de geração de chat.
  /// Quando vazia, utiliza <see cref="EmbeddingApiKey"/> como fallback quando configurado.
  /// </summary>
  public string ChatApiKey { get; init; } = string.Empty;

  /// <summary>
  /// Temperatura aplicada à geração de respostas (valor baixo favorece fidelidade doutrinária).
  /// </summary>
  public float ChatTemperature { get; init; } = 0.2f;

  /// <summary>
  /// Limite máximo de tokens de saída gerados por resposta do Assistente.
  /// </summary>
  public int ChatMaxOutputTokens { get; init; } = 1024;

  /// <summary>
  /// Comprimento máximo em caracteres permitido para a pergunta enviada pelo assinante.
  /// </summary>
  public int MaxQuestionLength { get; init; } = 2000;

  /// <summary>
  /// Quantidade máxima de mensagens recentes da sessão consideradas na reescrita de consulta e no contexto conversacional.
  /// </summary>
  public int MaxHistoryMessages { get; init; } = 6;

  /// <summary>
  /// Habilita a reescrita/expansão automática de perguntas de acompanhamento quando houver histórico na sessão.
  /// </summary>
  public bool EnableQueryRewrite { get; init; } = true;

  /// <summary>
  /// Cota diária máxima de perguntas concluídas por assinante (ADR-0038).
  /// </summary>
  public int DailyMessageQuotaPerUser { get; init; } = 50;

  /// <summary>
  /// Cota mensal máxima de tokens consumidos por assinante (ADR-0038).
  /// </summary>
  public long MonthlyTokenQuotaPerUser { get; init; } = 200_000;
}

