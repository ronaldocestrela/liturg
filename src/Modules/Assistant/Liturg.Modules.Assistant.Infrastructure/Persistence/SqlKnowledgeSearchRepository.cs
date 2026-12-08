using Liturg.Modules.Assistant.Domain.Knowledge;
using Liturg.SharedKernel;
using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Assistant.Infrastructure.Persistence;

/// <summary>
/// Implementação EF Core 10 + SQL Server 2025 da busca híbrida (lookup exato + distância vetorial nativa).
/// </summary>
public sealed class SqlKnowledgeSearchRepository(AssistantDbContext dbContext) : IKnowledgeSearchRepository
{
  /// <inheritdoc />
  public async Task<Result<IReadOnlyList<KnowledgeSearchHit>>> FindByCatechismParagraphsAsync(
    int startParagraph,
    int endParagraph,
    CancellationToken cancellationToken = default)
  {
    try
    {
      var rows = await dbContext.KnowledgeChunks
        .AsNoTracking()
        .Where(c =>
          c.SourceType == KnowledgeSourceTypeExtensions.CatechismCode &&
          c.ParagraphNumber != null &&
          c.ParagraphNumber >= startParagraph &&
          c.ParagraphNumber <= endParagraph)
        .OrderBy(c => c.ParagraphNumber)
        .Select(c => new
        {
          c.Id,
          c.ChunkKey,
          c.CanonicalReference,
          c.Content
        })
        .ToListAsync(cancellationToken);

      IReadOnlyList<KnowledgeSearchHit> hits = rows
        .Select(r => new KnowledgeSearchHit(
          r.Id,
          KnowledgeSourceType.Catechism,
          r.ChunkKey,
          r.CanonicalReference,
          r.Content,
          RelevanceScore: 1.0,
          KnowledgeMatchKind.ExactReference))
        .ToArray();

      return Result.Success(hits);
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      return Result.Failure<IReadOnlyList<KnowledgeSearchHit>>(KnowledgeErrors.PersistenceFailure);
    }
  }

  /// <inheritdoc />
  public async Task<Result<IReadOnlyList<KnowledgeSearchHit>>> FindByBibleReferenceAsync(
    string bookAbbreviation,
    int chapter,
    int? verseStart,
    int? verseEnd,
    CancellationToken cancellationToken = default)
  {
    try
    {
      var query = dbContext.KnowledgeChunks
        .AsNoTracking()
        .Where(c =>
          c.SourceType == KnowledgeSourceTypeExtensions.BibleCode &&
          c.BookAbbreviation == bookAbbreviation &&
          c.Chapter == chapter);

      if (verseStart.HasValue)
      {
        var effectiveEnd = verseEnd ?? verseStart.Value;
        query = query.Where(c =>
          c.VerseStart != null &&
          c.VerseEnd != null &&
          c.VerseStart <= effectiveEnd &&
          c.VerseEnd >= verseStart.Value);
      }

      var rows = await query
        .OrderBy(c => c.VerseStart)
        .Select(c => new
        {
          c.Id,
          c.ChunkKey,
          c.CanonicalReference,
          c.Content
        })
        .ToListAsync(cancellationToken);

      IReadOnlyList<KnowledgeSearchHit> hits = rows
        .Select(r => new KnowledgeSearchHit(
          r.Id,
          KnowledgeSourceType.Bible,
          r.ChunkKey,
          r.CanonicalReference,
          r.Content,
          RelevanceScore: 1.0,
          KnowledgeMatchKind.ExactReference))
        .ToArray();

      return Result.Success(hits);
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      return Result.Failure<IReadOnlyList<KnowledgeSearchHit>>(KnowledgeErrors.PersistenceFailure);
    }
  }

  /// <inheritdoc />
  public async Task<Result<IReadOnlyList<KnowledgeSearchHit>>> SearchByVectorAsync(
    ReadOnlyMemory<float> queryVector,
    string embeddingModel,
    int topK,
    double minimumSimilarity,
    CancellationToken cancellationToken = default)
  {
    try
    {
      var sqlVector = new SqlVector<float>(queryVector);
      var maxDistance = 1.0 - minimumSimilarity;

      // Calcula distância de cosseno diretamente no SQL Server 2025 via VECTOR_DISTANCE (ADR-0033).
      var rows = await dbContext.KnowledgeChunks
        .AsNoTracking()
        .Where(c => c.EmbeddingModel == embeddingModel)
        .Select(c => new
        {
          c.Id,
          c.SourceType,
          c.ChunkKey,
          c.CanonicalReference,
          c.Content,
          Distance = EF.Functions.VectorDistance("cosine", c.Embedding, sqlVector)
        })
        .Where(x => x.Distance <= maxDistance)
        .OrderBy(x => x.Distance)
        .Take(topK)
        .ToListAsync(cancellationToken);

      IReadOnlyList<KnowledgeSearchHit> hits = rows
        .Select(r => new KnowledgeSearchHit(
          r.Id,
          KnowledgeSourceTypeExtensions.FromCanonicalCode(r.SourceType),
          r.ChunkKey,
          r.CanonicalReference,
          r.Content,
          RelevanceScore: Math.Clamp(1.0 - r.Distance, 0.0, 1.0),
          KnowledgeMatchKind.SemanticVector))
        .ToArray();

      return Result.Success(hits);
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      return Result.Failure<IReadOnlyList<KnowledgeSearchHit>>(KnowledgeErrors.PersistenceFailure);
    }
  }
}
