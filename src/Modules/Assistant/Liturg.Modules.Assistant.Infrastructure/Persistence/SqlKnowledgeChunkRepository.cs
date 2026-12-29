using Liturg.Modules.Assistant.Domain.Knowledge;
using Liturg.SharedKernel;
using Liturg.SharedKernel.Bible;
using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Assistant.Infrastructure.Persistence;

/// <summary>
/// Implementação EF Core + SQL Server 2025 do repositório de escrita idempotente de chunks de conhecimento.
/// </summary>
public sealed class SqlKnowledgeChunkRepository(AssistantDbContext dbContext) : IKnowledgeChunkRepository
{
  /// <inheritdoc />
  public async Task<IReadOnlyDictionary<string, string>> GetExistingHashesAsync(
    KnowledgeSourceType sourceType,
    string corpusVersion,
    string embeddingModel,
    CancellationToken cancellationToken = default)
  {
    var sourceCode = sourceType.ToCanonicalCode();
    var rows = await dbContext.KnowledgeChunks
      .AsNoTracking()
      .Where(c => c.SourceType == sourceCode && c.CorpusVersion == corpusVersion && c.EmbeddingModel == embeddingModel)
      .Select(c => new { c.ChunkKey, c.ContentHash })
      .ToListAsync(cancellationToken);

    return rows.ToDictionary(r => r.ChunkKey, r => r.ContentHash, StringComparer.Ordinal);
  }

  /// <inheritdoc />
  public async Task<Result<int>> UpsertBatchAsync(
    IReadOnlyList<KnowledgeChunk> chunks,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(chunks);
    if (chunks.Count == 0)
    {
      return Result.Success(0);
    }

    try
    {
      var sourceCodes = chunks.Select(c => c.SourceType.ToCanonicalCode()).Distinct().ToArray();
      var versions = chunks.Select(c => c.CorpusVersion).Distinct().ToArray();
      var keys = chunks.Select(c => c.ChunkKey).Distinct().ToArray();

      var existing = await dbContext.KnowledgeChunks
        .Where(e => sourceCodes.Contains(e.SourceType) && versions.Contains(e.CorpusVersion) && keys.Contains(e.ChunkKey))
        .ToListAsync(cancellationToken);

      var existingMap = existing.ToDictionary(
        e => (e.SourceType, e.CorpusVersion, e.ChunkKey));

      foreach (var chunk in chunks)
      {
        var sourceCode = chunk.SourceType.ToCanonicalCode();
        var compositeKey = (sourceCode, chunk.CorpusVersion, chunk.ChunkKey);

        if (existingMap.TryGetValue(compositeKey, out var entity))
        {
          ApplyValues(entity, chunk, sourceCode);
        }
        else
        {
          entity = new KnowledgeChunkEntity { Id = chunk.Id };
          ApplyValues(entity, chunk, sourceCode);
          dbContext.KnowledgeChunks.Add(entity);
          existingMap[compositeKey] = entity;
        }
      }

      await dbContext.SaveChangesAsync(cancellationToken);
      return Result.Success(chunks.Count);
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      return Result.Failure<int>(KnowledgeErrors.PersistenceFailure);
    }
  }

  /// <inheritdoc />
  public async Task<Result<int>> DeleteObsoleteAsync(
    KnowledgeSourceType sourceType,
    string corpusVersion,
    IReadOnlyCollection<string> activeChunkKeys,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(activeChunkKeys);

    try
    {
      var sourceCode = sourceType.ToCanonicalCode();
      var activeSet = activeChunkKeys.ToHashSet(StringComparer.Ordinal);

      var candidates = await dbContext.KnowledgeChunks
        .Where(e => e.SourceType == sourceCode && e.CorpusVersion == corpusVersion)
        .Select(e => new { e.Id, e.ChunkKey })
        .ToListAsync(cancellationToken);

      var obsoleteIds = candidates
        .Where(c => !activeSet.Contains(c.ChunkKey))
        .Select(c => c.Id)
        .ToArray();

      if (obsoleteIds.Length == 0)
      {
        return Result.Success(0);
      }

      var deleted = await dbContext.KnowledgeChunks
        .Where(e => obsoleteIds.Contains(e.Id))
        .ExecuteDeleteAsync(cancellationToken);

      return Result.Success(deleted);
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      return Result.Failure<int>(KnowledgeErrors.PersistenceFailure);
    }
  }

  /// <inheritdoc />
  public Task<int> CountAsync(
    KnowledgeSourceType? sourceType = null,
    CancellationToken cancellationToken = default)
  {
    if (sourceType is null)
    {
      return dbContext.KnowledgeChunks.AsNoTracking().CountAsync(cancellationToken);
    }

    var sourceCode = sourceType.Value.ToCanonicalCode();
    return dbContext.KnowledgeChunks
      .AsNoTracking()
      .CountAsync(c => c.SourceType == sourceCode, cancellationToken);
  }

  private static void ApplyValues(KnowledgeChunkEntity entity, KnowledgeChunk chunk, string sourceCode)
  {
    entity.SourceType = sourceCode;
    entity.ChunkKey = chunk.ChunkKey;
    entity.CorpusVersion = chunk.CorpusVersion;
    entity.CanonicalReference = chunk.CanonicalReference;
    entity.Content = chunk.Content;
    entity.NormalizedContent = chunk.NormalizedContent;
    entity.ContentHash = chunk.ContentHash;
    entity.EmbeddingModel = chunk.EmbeddingModel;
    entity.Embedding = new SqlVector<float>(chunk.Embedding);
    entity.ParagraphNumber = chunk.ParagraphNumber;
    entity.PartTitle = chunk.PartTitle;
    entity.SectionTitle = chunk.SectionTitle;
    entity.ChapterTitle = chunk.ChapterTitle;
    entity.ArticleTitle = chunk.ArticleTitle;
    entity.Testament = chunk.Testament?.ToPortugueseLabel();
    entity.BookName = chunk.BookName;
    entity.BookAbbreviation = chunk.BookAbbreviation;
    entity.BookOrder = chunk.BookOrder;
    entity.Chapter = chunk.Chapter;
    entity.VerseStart = chunk.VerseStart;
    entity.VerseEnd = chunk.VerseEnd;
    entity.UpdatedAtUtc = chunk.UpdatedAtUtc;
  }
}
