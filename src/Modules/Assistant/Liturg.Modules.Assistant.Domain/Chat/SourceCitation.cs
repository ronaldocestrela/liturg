using Liturg.Modules.Assistant.Domain.Knowledge;
using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Domain.Chat;

/// <summary>
/// Value Object que representa uma citação verificável vinculada a um trecho recuperado da Bíblia Católica ou do CIC (ADR-0032).
/// </summary>
public sealed record SourceCitation
{
  /// <summary>
  /// Tamanho padrão máximo do excerto exibido no cartão de citação.
  /// </summary>
  public const int DefaultMaxExcerptLength = 360;

  private SourceCitation(
    Guid chunkId,
    KnowledgeSourceType sourceType,
    string canonicalReference,
    string excerpt,
    double relevanceScore)
  {
    ChunkId = chunkId;
    SourceType = sourceType;
    CanonicalReference = canonicalReference;
    Excerpt = excerpt;
    RelevanceScore = relevanceScore;
  }

  /// <summary>
  /// Identificador do <see cref="KnowledgeChunk"/> recuperado que fundamenta esta citação.
  /// </summary>
  public Guid ChunkId { get; }

  /// <summary>
  /// Origem oficial da fonte (<see cref="KnowledgeSourceType.Catechism"/> ou <see cref="KnowledgeSourceType.Bible"/>).
  /// </summary>
  public KnowledgeSourceType SourceType { get; }

  /// <summary>
  /// Referência canônica oficial (ex.: <c>CIC, n. 1324</c>, <c>Jo 6,51-58</c>).
  /// </summary>
  public string CanonicalReference { get; }

  /// <summary>
  /// Trecho correspondente recuperado do corpus oficial para conferência imediata pelo usuário.
  /// </summary>
  public string Excerpt { get; }

  /// <summary>
  /// Pontuação de relevância normalizada entre 0 e 1 atribuída pela busca híbrida.
  /// </summary>
  public double RelevanceScore { get; }

  /// <summary>
  /// Cria uma <see cref="SourceCitation"/> validada a partir dos campos explícitos.
  /// </summary>
  /// <param name="chunkId">Identificador do chunk recuperado.</param>
  /// <param name="sourceType">Origem oficial do trecho.</param>
  /// <param name="canonicalReference">Referência canônica.</param>
  /// <param name="excerpt">Trecho textual.</param>
  /// <param name="relevanceScore">Pontuação de relevância entre 0 e 1.</param>
  /// <returns><see cref="Result{T}"/> com a citação validada ou erro de domínio.</returns>
  public static Result<SourceCitation> Create(
    Guid chunkId,
    KnowledgeSourceType sourceType,
    string canonicalReference,
    string excerpt,
    double relevanceScore)
  {
    if (chunkId == Guid.Empty
        || string.IsNullOrWhiteSpace(canonicalReference)
        || string.IsNullOrWhiteSpace(excerpt)
        || relevanceScore is < 0.0 or > 1.0)
    {
      return Result.Failure<SourceCitation>(ChatErrors.InvalidCitation);
    }

    return Result.Success(
      new SourceCitation(
        chunkId,
        sourceType,
        canonicalReference.Trim(),
        KnowledgeChunk.NormalizeWhitespace(excerpt),
        Math.Round(relevanceScore, 4)));
  }

  /// <summary>
  /// Constrói uma <see cref="SourceCitation"/> verificada diretamente a partir de um <see cref="KnowledgeSearchHit"/>.
  /// </summary>
  /// <param name="hit">Trecho recuperado pela busca híbrida.</param>
  /// <param name="maxExcerptLength">Tamanho máximo do excerto retornado.</param>
  /// <returns><see cref="Result{T}"/> com a citação construída.</returns>
  public static Result<SourceCitation> FromSearchHit(
    KnowledgeSearchHit hit,
    int maxExcerptLength = DefaultMaxExcerptLength)
  {
    ArgumentNullException.ThrowIfNull(hit);

    var normalized = KnowledgeChunk.NormalizeWhitespace(hit.Content);
    var effectiveMax = Math.Max(20, maxExcerptLength);
    var excerpt = normalized.Length <= effectiveMax
      ? normalized
      : $"{normalized[..(effectiveMax - 3)].TrimEnd()}...";

    return Create(
      hit.ChunkId,
      hit.SourceType,
      hit.CanonicalReference,
      excerpt,
      Math.Clamp(hit.RelevanceScore, 0.0, 1.0));
  }
}
