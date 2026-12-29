using System.Security.Cryptography;
using System.Text;
using Liturg.SharedKernel;
using Liturg.SharedKernel.Bible;

namespace Liturg.Modules.Assistant.Domain.Knowledge;

/// <summary>
/// Rascunho imutável de um trecho de conhecimento pronto para geração de embedding e persistência.
/// </summary>
public sealed record KnowledgeChunkDraft(
  KnowledgeSourceType SourceType,
  string ChunkKey,
  string CorpusVersion,
  string CanonicalReference,
  string Content,
  string NormalizedContent,
  string ContentHash,
  int? ParagraphNumber,
  string? PartTitle,
  string? SectionTitle,
  string? ChapterTitle,
  string? ArticleTitle,
  Testament? Testament,
  string? BookName,
  string? BookAbbreviation,
  int? BookOrder,
  int? Chapter,
  int? VerseStart,
  int? VerseEnd)
{
  /// <summary>
  /// Monta o texto enriquecido com referência canônica e contexto hierárquico para vetorização semântica.
  /// </summary>
  /// <returns>Texto contextualizado destinado ao modelo de embeddings.</returns>
  public string BuildEmbeddingInput()
  {
    if (SourceType == KnowledgeSourceType.Catechism)
    {
      var hierarchy = string.Join(
        " > ",
        new[] { PartTitle, SectionTitle, ChapterTitle, ArticleTitle }
          .Where(s => !string.IsNullOrWhiteSpace(s)));

      return string.IsNullOrWhiteSpace(hierarchy)
        ? $"{CanonicalReference}: {Content}"
        : $"{CanonicalReference} ({hierarchy}): {Content}";
    }

    return $"{CanonicalReference} ({BookName}): {Content}";
  }
}

/// <summary>
/// Entidade de domínio que representa um trecho indexado da Bíblia Católica ou do Catecismo da Igreja Católica.
/// </summary>
public sealed class KnowledgeChunk
{
  private KnowledgeChunk(
    Guid id,
    KnowledgeSourceType sourceType,
    string chunkKey,
    string corpusVersion,
    string canonicalReference,
    string content,
    string normalizedContent,
    string contentHash,
    string embeddingModel,
    ReadOnlyMemory<float> embedding,
    int? paragraphNumber,
    string? partTitle,
    string? sectionTitle,
    string? chapterTitle,
    string? articleTitle,
    Testament? testament,
    string? bookName,
    string? bookAbbreviation,
    int? bookOrder,
    int? chapter,
    int? verseStart,
    int? verseEnd,
    DateTimeOffset updatedAtUtc)
  {
    Id = id;
    SourceType = sourceType;
    ChunkKey = chunkKey;
    CorpusVersion = corpusVersion;
    CanonicalReference = canonicalReference;
    Content = content;
    NormalizedContent = normalizedContent;
    ContentHash = contentHash;
    EmbeddingModel = embeddingModel;
    Embedding = embedding;
    ParagraphNumber = paragraphNumber;
    PartTitle = partTitle;
    SectionTitle = sectionTitle;
    ChapterTitle = chapterTitle;
    ArticleTitle = articleTitle;
    Testament = testament;
    BookName = bookName;
    BookAbbreviation = bookAbbreviation;
    BookOrder = bookOrder;
    Chapter = chapter;
    VerseStart = verseStart;
    VerseEnd = verseEnd;
    UpdatedAtUtc = updatedAtUtc;
  }

  /// <summary>
  /// Identificador único do trecho persistido.
  /// </summary>
  public Guid Id { get; }

  /// <summary>
  /// Origem oficial do trecho (<see cref="KnowledgeSourceType.Catechism"/> ou <see cref="KnowledgeSourceType.Bible"/>).
  /// </summary>
  public KnowledgeSourceType SourceType { get; }

  /// <summary>
  /// Chave determinística estável do trecho dentro da fonte e versão do corpus (ex.: <c>cic:1324</c>, <c>biblia:Jo:6:51-58</c>).
  /// </summary>
  public string ChunkKey { get; }

  /// <summary>
  /// Versão do corpus utilizado na ingestão (ex.: <c>cic-v1</c>, <c>biblia-cnbb-v1</c>).
  /// </summary>
  public string CorpusVersion { get; }

  /// <summary>
  /// Referência canônica exibida ao usuário e nas citações (ex.: <c>CIC, n. 1324</c>, <c>Jo 6,51-58</c>).
  /// </summary>
  public string CanonicalReference { get; }

  /// <summary>
  /// Texto original preservado para leitura e citação verificável.
  /// </summary>
  public string Content { get; }

  /// <summary>
  /// Texto normalizado utilizado no cálculo do hash de idempotência.
  /// </summary>
  public string NormalizedContent { get; }

  /// <summary>
  /// Hash SHA-256 em hexadecimal minúsculo do conteúdo normalizado e metadados canônicos.
  /// </summary>
  public string ContentHash { get; }

  /// <summary>
  /// Identificador do modelo de embedding utilizado para gerar <see cref="Embedding"/>.
  /// </summary>
  public string EmbeddingModel { get; }

  /// <summary>
  /// Vetor de embedding do trecho (dimensão padrão 1536 conforme ADR-0033).
  /// </summary>
  public ReadOnlyMemory<float> Embedding { get; }

  /// <summary>
  /// Número do parágrafo do Catecismo (1 a 2865), quando aplicável.
  /// </summary>
  public int? ParagraphNumber { get; }

  /// <summary>
  /// Título da Parte do Catecismo, quando aplicável.
  /// </summary>
  public string? PartTitle { get; }

  /// <summary>
  /// Título da Seção do Catecismo, quando aplicável.
  /// </summary>
  public string? SectionTitle { get; }

  /// <summary>
  /// Título do Capítulo do Catecismo, quando aplicável.
  /// </summary>
  public string? ChapterTitle { get; }

  /// <summary>
  /// Título do Artigo do Catecismo, quando aplicável.
  /// </summary>
  public string? ArticleTitle { get; }

  /// <summary>
  /// Testamento bíblico, quando aplicável.
  /// </summary>
  public Testament? Testament { get; }

  /// <summary>
  /// Nome canônico do livro bíblico, quando aplicável.
  /// </summary>
  public string? BookName { get; }

  /// <summary>
  /// Abreviação canônica do livro bíblico (padrão CNBB), quando aplicável.
  /// </summary>
  public string? BookAbbreviation { get; }

  /// <summary>
  /// Ordem canônica do livro na Bíblia Católica (1 a 73), quando aplicável.
  /// </summary>
  public int? BookOrder { get; }

  /// <summary>
  /// Número do capítulo bíblico, quando aplicável.
  /// </summary>
  public int? Chapter { get; }

  /// <summary>
  /// Versículo inicial da janela contígua, quando aplicável.
  /// </summary>
  public int? VerseStart { get; }

  /// <summary>
  /// Versículo final da janela contígua, quando aplicável.
  /// </summary>
  public int? VerseEnd { get; }

  /// <summary>
  /// Instante UTC da última indexação ou atualização do trecho.
  /// </summary>
  public DateTimeOffset UpdatedAtUtc { get; }

  /// <summary>
  /// Cria um <see cref="KnowledgeChunk"/> validado a partir de um rascunho e de seu vetor de embedding.
  /// </summary>
  /// <param name="draft">Rascunho validado produzido pelos chunkers de domínio.</param>
  /// <param name="embeddingModel">Identificador do modelo de embedding utilizado.</param>
  /// <param name="embedding">Vetor numérico gerado pelo provedor de embeddings.</param>
  /// <param name="expectedDimensions">Dimensão esperada do vetor (padrão 1536).</param>
  /// <param name="updatedAtUtc">Instante UTC da persistência.</param>
  /// <param name="id">Identificador opcional (gera novo GUID quando omitido).</param>
  /// <returns><see cref="Result{T}"/> com a entidade validada ou erro de domínio.</returns>
  public static Result<KnowledgeChunk> Create(
    KnowledgeChunkDraft draft,
    string embeddingModel,
    ReadOnlyMemory<float> embedding,
    int expectedDimensions,
    DateTimeOffset updatedAtUtc,
    Guid? id = null)
  {
    ArgumentNullException.ThrowIfNull(draft);

    if (string.IsNullOrWhiteSpace(embeddingModel))
    {
      return Result.Failure<KnowledgeChunk>(KnowledgeErrors.MissingEmbeddingModel);
    }

    if (expectedDimensions <= 0 || embedding.Length != expectedDimensions)
    {
      return Result.Failure<KnowledgeChunk>(KnowledgeErrors.InvalidEmbeddingDimensions);
    }

    return Result.Success(
      new KnowledgeChunk(
        id ?? Guid.NewGuid(),
        draft.SourceType,
        draft.ChunkKey,
        draft.CorpusVersion,
        draft.CanonicalReference,
        draft.Content,
        draft.NormalizedContent,
        draft.ContentHash,
        embeddingModel.Trim(),
        embedding,
        draft.ParagraphNumber,
        draft.PartTitle,
        draft.SectionTitle,
        draft.ChapterTitle,
        draft.ArticleTitle,
        draft.Testament,
        draft.BookName,
        draft.BookAbbreviation,
        draft.BookOrder,
        draft.Chapter,
        draft.VerseStart,
        draft.VerseEnd,
        updatedAtUtc));
  }

  /// <summary>
  /// Reconstitui um <see cref="KnowledgeChunk"/> a partir de dados já persistidos no repositório.
  /// </summary>
  public static KnowledgeChunk Reconstitute(
    Guid id,
    KnowledgeSourceType sourceType,
    string chunkKey,
    string corpusVersion,
    string canonicalReference,
    string content,
    string normalizedContent,
    string contentHash,
    string embeddingModel,
    ReadOnlyMemory<float> embedding,
    int? paragraphNumber,
    string? partTitle,
    string? sectionTitle,
    string? chapterTitle,
    string? articleTitle,
    Testament? testament,
    string? bookName,
    string? bookAbbreviation,
    int? bookOrder,
    int? chapter,
    int? verseStart,
    int? verseEnd,
    DateTimeOffset updatedAtUtc) =>
    new(
      id,
      sourceType,
      chunkKey,
      corpusVersion,
      canonicalReference,
      content,
      normalizedContent,
      contentHash,
      embeddingModel,
      embedding,
      paragraphNumber,
      partTitle,
      sectionTitle,
      chapterTitle,
      articleTitle,
      testament,
      bookName,
      bookAbbreviation,
      bookOrder,
      chapter,
      verseStart,
      verseEnd,
      updatedAtUtc);

  /// <summary>
  /// Normaliza espaços em branco de um texto preservando acentuação e pontuação para leitura consistente.
  /// </summary>
  /// <param name="text">Texto bruto.</param>
  /// <returns>Texto com espaços colapsados e extremidades aparadas.</returns>
  public static string NormalizeWhitespace(string text)
  {
    if (string.IsNullOrWhiteSpace(text))
    {
      return string.Empty;
    }

    var sb = new StringBuilder(text.Length);
    var inWhitespace = false;

    foreach (var ch in text.Trim())
    {
      if (char.IsWhiteSpace(ch))
      {
        if (!inWhitespace)
        {
          sb.Append(' ');
          inWhitespace = true;
        }
      }
      else
      {
        sb.Append(ch);
        inWhitespace = false;
      }
    }

    return sb.ToString();
  }

  /// <summary>
  /// Calcula o hash SHA-256 determinístico para controle de idempotência na ingestão.
  /// </summary>
  /// <param name="sourceType">Tipo de origem doutrinária.</param>
  /// <param name="corpusVersion">Versão do corpus.</param>
  /// <param name="canonicalReference">Referência canônica.</param>
  /// <param name="normalizedContent">Texto normalizado.</param>
  /// <param name="hierarchyContext">Contexto hierárquico adicional (ex.: títulos do CIC).</param>
  /// <returns>Hash SHA-256 em hexadecimal minúsculo (64 caracteres).</returns>
  public static string ComputeContentHash(
    KnowledgeSourceType sourceType,
    string corpusVersion,
    string canonicalReference,
    string normalizedContent,
    string? hierarchyContext = null)
  {
    var payload = $"{sourceType.ToCanonicalCode()}|{corpusVersion.Trim()}|{canonicalReference.Trim()}|{hierarchyContext?.Trim() ?? string.Empty}|{normalizedContent}";
    var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
    return Convert.ToHexStringLower(bytes);
  }
}

/// <summary>
/// Indica qual camada da busca híbrida (ADR-0033) recuperou um trecho da base de conhecimento.
/// </summary>
public enum KnowledgeMatchKind
{
  /// <summary>
  /// Recuperado pela Camada 1 (correspondência exata por referência canônica do CIC ou da Bíblia).
  /// </summary>
  ExactReference = 1,

  /// <summary>
  /// Recuperado pela Camada 2 (similaridade semântica via distância de cosseno no SQL Server 2025).
  /// </summary>
  SemanticVector = 2
}

/// <summary>
/// Resultado individual retornado pela busca híbrida na base de conhecimento.
/// </summary>
/// <param name="ChunkId">Identificador do trecho recuperado.</param>
/// <param name="SourceType">Origem oficial (<see cref="KnowledgeSourceType.Catechism"/> ou <see cref="KnowledgeSourceType.Bible"/>).</param>
/// <param name="ChunkKey">Chave determinística do trecho.</param>
/// <param name="CanonicalReference">Referência canônica (ex.: <c>CIC, n. 1324</c>, <c>Jo 6,51-58</c>).</param>
/// <param name="Content">Texto integral do trecho recuperado.</param>
/// <param name="RelevanceScore">Pontuação de relevância normalizada entre 0 e 1 (1,0 para referência exata).</param>
/// <param name="MatchKind">Camada de recuperação responsável pelo resultado.</param>
public sealed record KnowledgeSearchHit(
  Guid ChunkId,
  KnowledgeSourceType SourceType,
  string ChunkKey,
  string CanonicalReference,
  string Content,
  double RelevanceScore,
  KnowledgeMatchKind MatchKind);
