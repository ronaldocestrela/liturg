using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Bible.Infrastructure.Persistence;

/// <summary>
/// Implementação EF Core + SQL Server de <see cref="IBibleIngestionRepository"/> para upsert idempotente do corpus bíblico.
/// </summary>
public sealed class SqlBibleIngestionRepository(
  BibleDbContext dbContext,
  TimeProvider timeProvider) : IBibleIngestionRepository
{
  private const int ChapterBatchSize = 200;

  private static readonly Error PersistenceFailure = new(
    "Bible.PersistenceFailure",
    "Não foi possível persistir o corpus bíblico no SQL Server.",
    ErrorType.ExternalFailure);

  /// <summary>
  /// Inicializa o repositório utilizando <see cref="TimeProvider.System"/>.
  /// </summary>
  /// <param name="dbContext">Contexto EF Core do módulo <c>Bible</c>.</param>
  public SqlBibleIngestionRepository(BibleDbContext dbContext)
    : this(dbContext, TimeProvider.System)
  {
  }

  /// <inheritdoc />
  public async Task<IReadOnlyDictionary<int, string>> GetExistingChapterHashesAsync(
    CancellationToken cancellationToken = default)
  {
    var rows = await dbContext.Chapters
      .AsNoTracking()
      .Select(c => new { c.CanonicalIndex, c.ContentHash })
      .ToListAsync(cancellationToken);

    return rows.ToDictionary(r => r.CanonicalIndex, r => r.ContentHash);
  }

  /// <inheritdoc />
  public async Task<Result<int>> UpsertBooksAsync(
    IReadOnlyList<BibleBook> books,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(books);
    if (books.Count == 0)
    {
      return Result.Success(0);
    }

    try
    {
      var now = timeProvider.GetUtcNow();
      var orders = books.Select(b => b.Order).Distinct().ToArray();

      var existing = await dbContext.Books
        .Where(e => orders.Contains(e.Order))
        .ToDictionaryAsync(e => e.Order, cancellationToken);

      foreach (var book in books)
      {
        if (existing.TryGetValue(book.Order, out var entity))
        {
          ApplyValues(entity, book, now);
        }
        else
        {
          entity = new BibleBookEntity { Order = book.Order };
          ApplyValues(entity, book, now);
          dbContext.Books.Add(entity);
          existing[book.Order] = entity;
        }
      }

      await dbContext.SaveChangesAsync(cancellationToken);
      return Result.Success(books.Count);
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      return Result.Failure<int>(PersistenceFailure);
    }
  }

  /// <inheritdoc />
  public async Task<Result<int>> UpsertChaptersAsync(
    IReadOnlyList<BibleChapter> chapters,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(chapters);
    if (chapters.Count == 0)
    {
      return Result.Success(0);
    }

    try
    {
      var now = timeProvider.GetUtcNow();

      // Processa em lotes de 200 capítulos para respeitar o limite de parâmetros do SQL Server e manter memória controlada.
      for (var offset = 0; offset < chapters.Count; offset += ChapterBatchSize)
      {
        var count = Math.Min(ChapterBatchSize, chapters.Count - offset);
        var batch = new BibleChapter[count];
        for (var i = 0; i < count; i++)
        {
          batch[i] = chapters[offset + i];
        }

        var indices = batch.Select(c => c.CanonicalIndex).Distinct().ToArray();
        var existing = await dbContext.Chapters
          .Where(e => indices.Contains(e.CanonicalIndex))
          .ToDictionaryAsync(e => e.CanonicalIndex, cancellationToken);

        foreach (var chapter in batch)
        {
          if (existing.TryGetValue(chapter.CanonicalIndex, out var entity))
          {
            ApplyValues(entity, chapter, now);
          }
          else
          {
            entity = new BibleChapterEntity { CanonicalIndex = chapter.CanonicalIndex };
            ApplyValues(entity, chapter, now);
            dbContext.Chapters.Add(entity);
            existing[chapter.CanonicalIndex] = entity;
          }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        dbContext.ChangeTracker.Clear();
      }

      return Result.Success(chapters.Count);
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      return Result.Failure<int>(PersistenceFailure);
    }
  }

  /// <inheritdoc />
  public Task<int> CountChaptersAsync(CancellationToken cancellationToken = default) =>
    dbContext.Chapters.AsNoTracking().CountAsync(cancellationToken);

  private static void ApplyValues(BibleBookEntity entity, BibleBook book, DateTimeOffset updatedAtUtc)
  {
    entity.Abbreviation = book.Abbreviation;
    entity.CanonicalName = book.CanonicalName;
    entity.Testament = book.Testament;
    entity.IsDeuterocanonical = book.IsDeuterocanonical;
    entity.ChapterCount = book.ChapterCount;
    entity.VerseCount = book.VerseCount;
    entity.UpdatedAtUtc = updatedAtUtc;
  }

  private static void ApplyValues(BibleChapterEntity entity, BibleChapter chapter, DateTimeOffset updatedAtUtc)
  {
    entity.BookOrder = chapter.BookOrder;
    entity.BookAbbreviation = chapter.BookAbbreviation;
    entity.BookName = chapter.BookName;
    entity.ChapterNumber = chapter.ChapterNumber;
    entity.VerseCount = chapter.VerseCount;
    entity.CorpusVersion = chapter.CorpusVersion;
    entity.TranslationName = chapter.TranslationName;
    entity.ContentHash = chapter.ContentHash;
    entity.VersesJson = BibleVerseJsonSerializer.Serialize(chapter.Verses);
    entity.UpdatedAtUtc = updatedAtUtc;
  }
}
