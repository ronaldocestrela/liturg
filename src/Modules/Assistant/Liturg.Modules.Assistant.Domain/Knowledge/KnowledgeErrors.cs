using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Domain.Knowledge;

/// <summary>
/// Catálogo de erros de domínio e validação previsíveis da base de conhecimento e ingestão RAG.
/// </summary>
public static class KnowledgeErrors
{
  /// <summary>
  /// Versão do corpus ausente ou em branco.
  /// </summary>
  public static readonly Error InvalidCorpusVersion = new(
    "assistant.knowledge.invalid_corpus_version",
    "A versão do corpus deve ser informada.",
    ErrorType.Validation);

  /// <summary>
  /// Conteúdo textual do trecho vazio ou composto apenas por espaços.
  /// </summary>
  public static readonly Error EmptyContent = new(
    "assistant.knowledge.empty_content",
    "O conteúdo textual do trecho não pode ser vazio.",
    ErrorType.Validation);

  /// <summary>
  /// Número de parágrafo fora do intervalo oficial do Catecismo da Igreja Católica (1 a 2865).
  /// </summary>
  public static readonly Error InvalidCatechismParagraphNumber = new(
    "assistant.knowledge.invalid_catechism_paragraph",
    "O número do parágrafo do Catecismo deve estar entre 1 e 2865.",
    ErrorType.Validation);

  /// <summary>
  /// Parágrafo duplicado encontrado no arquivo do Catecismo.
  /// </summary>
  public static readonly Error DuplicateCatechismParagraph = new(
    "assistant.knowledge.duplicate_catechism_paragraph",
    "Foram encontrados parágrafos duplicados no Catecismo da Igreja Católica.",
    ErrorType.Validation);

  /// <summary>
  /// Livro bíblico não reconhecido no cânon oficial de 73 livros da Bíblia Católica.
  /// </summary>
  public static readonly Error UnknownBibleBook = new(
    "assistant.knowledge.unknown_bible_book",
    "O livro informado não pertence ao cânon oficial dos 73 livros da Bíblia Católica.",
    ErrorType.Validation);

  /// <summary>
  /// Capítulo ou versículo bíblico inválido ou duplicado.
  /// </summary>
  public static readonly Error InvalidBibleStructure = new(
    "assistant.knowledge.invalid_bible_structure",
    "A estrutura de capítulos e versículos bíblicos contém numeração inválida ou duplicada.",
    ErrorType.Validation);

  /// <summary>
  /// Parâmetros de janela ou sobreposição de versículos fora das diretrizes da ADR-0033.
  /// </summary>
  public static readonly Error InvalidBibleChunkingOptions = new(
    "assistant.knowledge.invalid_bible_chunking_options",
    "A janela de versículos deve estar entre 4 e 8, com overlap entre 1 e 2.",
    ErrorType.Validation);

  /// <summary>
  /// Nome do modelo de embedding ausente.
  /// </summary>
  public static readonly Error MissingEmbeddingModel = new(
    "assistant.knowledge.missing_embedding_model",
    "O modelo de embedding deve ser configurado antes da ingestão ou busca vetorial.",
    ErrorType.Validation);

  /// <summary>
  /// Vetor de embedding com dimensão incompatível com a coluna configurada no SQL Server (ADR-0033).
  /// </summary>
  public static readonly Error InvalidEmbeddingDimensions = new(
    "assistant.knowledge.invalid_embedding_dimensions",
    "A dimensão do vetor de embedding não corresponde à dimensão esperada pelo esquema vetorial.",
    ErrorType.Validation);

  /// <summary>
  /// Provedor de geração de embeddings indisponível ou não configurado.
  /// </summary>
  public static readonly Error EmbeddingProviderUnavailable = new(
    "assistant.knowledge.embedding_provider_unavailable",
    "O provedor de geração de embeddings não está configurado ou falhou ao responder.",
    ErrorType.ExternalFailure);

  /// <summary>
  /// Consulta de busca vazia ou parâmetros inválidos.
  /// </summary>
  public static readonly Error InvalidSearchQuery = new(
    "assistant.knowledge.invalid_search_query",
    "A consulta de busca deve conter texto não vazio e parâmetros positivos.",
    ErrorType.Validation);

  /// <summary>
  /// Falha ao persistir ou consultar a base de conhecimento no SQL Server.
  /// </summary>
  public static readonly Error PersistenceFailure = new(
    "assistant.knowledge.persistence_failure",
    "Não foi possível concluir a operação na base de conhecimento do SQL Server.",
    ErrorType.ExternalFailure);
}
