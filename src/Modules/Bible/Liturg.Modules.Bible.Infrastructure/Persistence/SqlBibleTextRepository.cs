using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel.Bible;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Bible.Infrastructure.Persistence;

/// <summary>
/// Implementação EF Core + SQL Server de <see cref="IBibleTextRepository"/> para leitura dos livros e capítulos canônicos.
/// </summary>
public sealed class SqlBibleTextRepository(BibleDbContext dbContext) : IBibleTextRepository
{
  /// <inheritdoc />
  public async Task<IReadOnlyList<BibleBook>> GetAllBooksAsync(CancellationToken cancellationToken = default)
  {
    var entities = await dbContext.Books
      .AsNoTracking()
      .OrderBy(b => b.Order)
      .ToListAsync(cancellationToken);

    return entities.Select(ToDomain).ToArray();
  }

  /// <inheritdoc />
  public async Task<BibleBook?> GetBookByOrderAsync(int bookOrder, CancellationToken cancellationToken = default)
  {
    if (bookOrder is < 1 or > BibleModule.ExpectedBookCount)
    {
      return null;
    }

    var entity = await dbContext.Books
      .AsNoTracking()
      .FirstOrDefaultAsync(b => b.Order == bookOrder, cancellationToken);

    return entity is null ? null : ToDomain(entity);
  }

  /// <inheritdoc />
  public async Task<BibleBook?> GetBookByAbbreviationAsync(
    string abbreviation,
    CancellationToken cancellationToken = default)
  {
    if (string.IsNullOrWhiteSpace(abbreviation))
    {
      return null;
    }

    if (CatholicBibleCanon.TryResolve(abbreviation, out var canonical) && canonical is not null)
    {
      return await GetBookByOrderAsync(canonical.Order, cancellationToken);
    }

    var normalized = abbreviation.Trim();
    var entity = await dbContext.Books
      .AsNoTracking()
      .FirstOrDefaultAsync(b => b.Abbreviation == normalized, cancellationToken);

    return entity is null ? null : ToDomain(entity);
  }

  /// <inheritdoc />
  public async Task<BibleChapter?> GetChapterByCanonicalIndexAsync(
    int canonicalIndex,
    CancellationToken cancellationToken = default)
  {
    if (canonicalIndex <= 0)
    {
      return null;
    }

    var entity = await dbContext.Chapters
      .AsNoTracking()
      .FirstOrDefaultAsync(c => c.CanonicalIndex == canonicalIndex, cancellationToken);

    return entity is null ? null : ToDomain(entity);
  }

  /// <inheritdoc />
  public async Task<BibleChapter?> GetChapterAsync(
    int bookOrder,
    int chapterNumber,
    CancellationToken cancellationToken = default)
  {
    if (bookOrder is < 1 or > BibleModule.ExpectedBookCount || chapterNumber <= 0)
    {
      return null;
    }

    var entity = await dbContext.Chapters
      .AsNoTracking()
      .FirstOrDefaultAsync(
        c => c.BookOrder == bookOrder && c.ChapterNumber == chapterNumber,
        cancellationToken);

    return entity is null ? null : ToDomain(entity);
  }

  /// <inheritdoc />
  public async Task<BibleChapter?> GetChapterByAbbreviationAsync(
    string bookAbbreviation,
    int chapterNumber,
    CancellationToken cancellationToken = default)
  {
    if (string.IsNullOrWhiteSpace(bookAbbreviation) || chapterNumber <= 0)
    {
      return null;
    }

    if (CatholicBibleCanon.TryResolve(bookAbbreviation, out var canonical) && canonical is not null)
    {
      return await GetChapterAsync(canonical.Order, chapterNumber, cancellationToken);
    }

    var normalized = bookAbbreviation.Trim();
    var entity = await dbContext.Chapters
      .AsNoTracking()
      .FirstOrDefaultAsync(
        c => c.BookAbbreviation == normalized && c.ChapterNumber == chapterNumber,
        cancellationToken);

    return entity is null ? null : ToDomain(entity);
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<BibleChapter>> GetChaptersByCanonicalIndicesAsync(
    IReadOnlyCollection<int> canonicalIndices,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(canonicalIndices);
    if (canonicalIndices.Count == 0)
    {
      return [];
    }

    var distinct = canonicalIndices.Where(i => i > 0).Distinct().ToArray();
    if (distinct.Length == 0)
    {
      return [];
    }

    var entities = await dbContext.Chapters
      .AsNoTracking()
      .Where(c => distinct.Contains(c.CanonicalIndex))
      .OrderBy(c => c.CanonicalIndex)
      .ToListAsync(cancellationToken);

    return entities.Select(ToDomain).ToArray();
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<BibleChapterWeight>> GetAllChapterWeightsAsync(
    CancellationToken cancellationToken = default)
  {
    var rows = await dbContext.Chapters
      .AsNoTracking()
      .OrderBy(c => c.CanonicalIndex)
      .Select(c => new BibleChapterWeight(c.CanonicalIndex, c.VerseCount))
      .ToListAsync(cancellationToken);

    return rows;
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<BibleChapterCatalogEntry>> GetChapterCatalogAsync(
    CancellationToken cancellationToken = default)
  {
    var rows = await dbContext.Chapters
      .AsNoTracking()
      .OrderBy(c => c.CanonicalIndex)
      .Select(c => new
      {
        c.CanonicalIndex,
        c.BookOrder,
        c.BookAbbreviation,
        c.BookName,
        c.ChapterNumber,
        c.VerseCount
      })
      .ToListAsync(cancellationToken);

    var result = new BibleChapterCatalogEntry[rows.Count];
    for (var i = 0; i < rows.Count; i++)
    {
      var row = rows[i];
      var testament = row.BookOrder is >= 1 and <= BibleModule.ExpectedBookCount
        ? CatholicBibleCanon.Books[row.BookOrder - 1].Testament
        : Testament.OldTestament;

      result[i] = new BibleChapterCatalogEntry(
        row.CanonicalIndex,
        row.BookOrder,
        row.BookAbbreviation,
        row.BookName,
        testament,
        row.ChapterNumber,
        row.VerseCount);
    }

    return Array.AsReadOnly(result);
  }

  private static BibleBook ToDomain(BibleBookEntity entity) =>
    new(
      entity.Order,
      entity.Abbreviation,
      entity.CanonicalName,
      entity.Testament,
      entity.IsDeuterocanonical,
      entity.ChapterCount,
      entity.VerseCount);

  private static BibleChapter ToDomain(BibleChapterEntity entity) =>
    new(
      entity.CanonicalIndex,
      entity.BookOrder,
      entity.BookAbbreviation,
      entity.BookName,
      entity.ChapterNumber,
      entity.VerseCount,
      entity.CorpusVersion,
      entity.TranslationName,
      entity.ContentHash,
      BibleVerseJsonSerializer.Deserialize(entity.VersesJson));
}
