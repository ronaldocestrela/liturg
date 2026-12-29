using Liturg.Modules.Bible.Application.Ingestion;
using Liturg.Modules.Bible.Domain;
using Liturg.Modules.Bible.Infrastructure.Persistence;
using Liturg.SharedKernel.Bible;
using Liturg.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Tests.Integration.Bible;

/// <summary>
/// Valida a migration do schema <c>bible</c>, a ingestão idempotente por <c>ContentHash</c> e a leitura via
/// <see cref="IBibleTextRepository"/> no SQL Server 2025 usando o corpus real <c>docs/data_fonts/biblia-catolica.json</c> (ADR-0052).
/// </summary>
[Collection(nameof(SqlIntegrationCollection))]
public sealed class SqlBibleIngestionAndTextRepositoryTests(SqlServerFixture sql)
{
  private BibleDbContext CreateDbContext()
  {
    var options = new DbContextOptionsBuilder<BibleDbContext>()
      .UseSqlServer(
        sql.ConnectionString,
        s => s.MigrationsAssembly(typeof(BibleDbContext).Assembly.GetName().Name))
      .Options;
    return new BibleDbContext(options);
  }

  /// <summary>
  /// Garante dry-run sem escrita, primeira ingestão integral (73 livros / 1.301 capítulos / 34.746 versículos),
  /// reexecução idempotente sem reescrita, atualização seletiva por <c>ContentHash</c> e consultas via <see cref="IBibleTextRepository"/>.
  /// </summary>
  [Fact]
  public async Task Real_bible_corpus_ingestion_is_idempotent_and_readable_against_sql_server_2025()
  {
    await using var db = CreateDbContext();
    await db.Database.MigrateAsync();

    // Limpa estado prévio caso o container compartilhado já tenha sido populado em outro teste.
    await db.Chapters.ExecuteDeleteAsync();
    await db.Books.ExecuteDeleteAsync();

    var bibleJsonPath = LocateRealBibleJsonPath();
    BibleCorpusDocument document;
    await using (var stream = File.OpenRead(bibleJsonPath))
    {
      var parseResult = await BibleCorpusJsonSerializer.DeserializeAsync(stream);
      Assert.True(parseResult.IsSuccess, parseResult.IsFailure ? parseResult.Error.Message : string.Empty);
      document = parseResult.Value;
    }

    var ingestionRepo = new SqlBibleIngestionRepository(db);
    var textRepo = new SqlBibleTextRepository(db);
    var command = new IngestBibleCorpusCommand(ingestionRepo);

    // 1. Dry-run valida e contabiliza alterações sem persistir no banco.
    var dryRunResult = await command.ExecuteAsync(new IngestBibleCorpusRequest(document, DryRun: true));
    Assert.True(dryRunResult.IsSuccess, dryRunResult.IsFailure ? dryRunResult.Error.Message : string.Empty);
    Assert.True(dryRunResult.Value.DryRun);
    Assert.Equal(BibleModule.ExpectedBookCount, dryRunResult.Value.TotalBooks);
    Assert.Equal(BibleModule.ExpectedChapterCount, dryRunResult.Value.TotalChapters);
    Assert.Equal(BibleModule.ExpectedVerseCount, dryRunResult.Value.TotalVerses);
    Assert.Equal(BibleModule.ExpectedChapterCount, dryRunResult.Value.InsertedChapters);
    Assert.Equal(0, dryRunResult.Value.UpdatedChapters);
    Assert.Equal(0, dryRunResult.Value.SkippedUnchangedChapters);
    Assert.Equal(0, await ingestionRepo.CountChaptersAsync());

    // 2. Primeira ingestão real persiste todos os 73 livros e 1.301 capítulos.
    var firstRunResult = await command.ExecuteAsync(new IngestBibleCorpusRequest(document, DryRun: false));
    Assert.True(firstRunResult.IsSuccess, firstRunResult.IsFailure ? firstRunResult.Error.Message : string.Empty);
    Assert.False(firstRunResult.Value.DryRun);
    Assert.Equal(BibleModule.ExpectedBookCount, firstRunResult.Value.TotalBooks);
    Assert.Equal(BibleModule.ExpectedChapterCount, firstRunResult.Value.TotalChapters);
    Assert.Equal(BibleModule.ExpectedVerseCount, firstRunResult.Value.TotalVerses);
    Assert.Equal(BibleModule.ExpectedChapterCount, firstRunResult.Value.InsertedChapters);
    Assert.Equal(0, firstRunResult.Value.UpdatedChapters);
    Assert.Equal(0, firstRunResult.Value.SkippedUnchangedChapters);
    Assert.Equal(BibleModule.ExpectedChapterCount, await ingestionRepo.CountChaptersAsync());

    // 3. Segunda ingestão idêntica pula todos os 1.301 capítulos via ContentHash.
    var secondRunResult = await command.ExecuteAsync(new IngestBibleCorpusRequest(document, DryRun: false));
    Assert.True(secondRunResult.IsSuccess, secondRunResult.IsFailure ? secondRunResult.Error.Message : string.Empty);
    Assert.Equal(0, secondRunResult.Value.InsertedChapters);
    Assert.Equal(0, secondRunResult.Value.UpdatedChapters);
    Assert.Equal(BibleModule.ExpectedChapterCount, secondRunResult.Value.SkippedUnchangedChapters);

    // 4. Consultas de leitura via IBibleTextRepository.
    var allBooks = await textRepo.GetAllBooksAsync();
    Assert.Equal(BibleModule.ExpectedBookCount, allBooks.Count);
    Assert.Equal("Gn", allBooks[0].Abbreviation);
    Assert.Equal(1, allBooks[0].Order);
    Assert.Equal(Testament.OldTestament, allBooks[0].Testament);
    Assert.Equal("Ap", allBooks[^1].Abbreviation);
    Assert.Equal(73, allBooks[^1].Order);
    Assert.Equal(Testament.NewTestament, allBooks[^1].Testament);
    Assert.Equal(7, allBooks.Count(b => b.IsDeuterocanonical));

    var genesisByOrder = await textRepo.GetBookByOrderAsync(1);
    Assert.NotNull(genesisByOrder);
    Assert.Equal("Gênesis", genesisByOrder.CanonicalName);

    var maccabees = await textRepo.GetBookByAbbreviationAsync("2Mc");
    Assert.NotNull(maccabees);
    Assert.True(maccabees.IsDeuterocanonical);

    var genesisLower = await textRepo.GetBookByAbbreviationAsync("gn");
    Assert.NotNull(genesisLower);
    Assert.Equal(1, genesisLower.Order);

    var genesisChapter1 = await textRepo.GetChapterByCanonicalIndexAsync(1);
    Assert.NotNull(genesisChapter1);
    Assert.Equal(1, genesisChapter1.BookOrder);
    Assert.Equal("Gn", genesisChapter1.BookAbbreviation);
    Assert.Equal(1, genesisChapter1.ChapterNumber);
    Assert.Equal(genesisChapter1.VerseCount, genesisChapter1.Verses.Count);
    Assert.Equal(1, genesisChapter1.Verses[0].Number);
    Assert.StartsWith("No princípio", genesisChapter1.Verses[0].Text, StringComparison.Ordinal);

    var genesisByOrderAndChapter = await textRepo.GetChapterAsync(1, 1);
    Assert.NotNull(genesisByOrderAndChapter);
    Assert.Equal(genesisChapter1.ContentHash, genesisByOrderAndChapter.ContentHash);

    var johnChapter1 = await textRepo.GetChapterByAbbreviationAsync("Jo", 1);
    Assert.NotNull(johnChapter1);
    Assert.Equal("Jo", johnChapter1.BookAbbreviation);
    Assert.Equal(1, johnChapter1.ChapterNumber);
    Assert.NotEmpty(johnChapter1.Verses);

    var batch = await textRepo.GetChaptersByCanonicalIndicesAsync([1301, 1, 500, 1]);
    Assert.Equal(3, batch.Count);
    Assert.Equal([1, 500, 1301], batch.Select(c => c.CanonicalIndex).ToArray());

    var weights = await textRepo.GetAllChapterWeightsAsync();
    Assert.Equal(BibleModule.ExpectedChapterCount, weights.Count);
    Assert.Equal(BibleModule.ExpectedVerseCount, weights.Sum(w => w.VerseCount));

    var planResult = BibleReadingPlanScheduler.Schedule(weights, BibleModule.DefaultPlanDays);
    Assert.True(planResult.IsSuccess);
    Assert.Equal(BibleModule.DefaultPlanDays, planResult.Value.Days.Count);
    Assert.Equal(BibleModule.ExpectedChapterCount, planResult.Value.TotalChapters);
    Assert.Equal(BibleModule.ExpectedVerseCount, planResult.Value.TotalVerses);

    // 5. Atualização seletiva: alterar 1 versículo reescreve apenas 1 capítulo (os outros 1.300 são pulados).
    var modifiedDocument = CloneWithModifiedGenesisVerse1(document, "No princípio, Deus criou os céus e a terra. [revisão]");
    var updateRunResult = await command.ExecuteAsync(new IngestBibleCorpusRequest(modifiedDocument, DryRun: false));
    Assert.True(updateRunResult.IsSuccess);
    Assert.Equal(0, updateRunResult.Value.InsertedChapters);
    Assert.Equal(1, updateRunResult.Value.UpdatedChapters);
    Assert.Equal(BibleModule.ExpectedChapterCount - 1, updateRunResult.Value.SkippedUnchangedChapters);

    var updatedGenesis1 = await textRepo.GetChapterByCanonicalIndexAsync(1);
    Assert.NotNull(updatedGenesis1);
    Assert.Equal("No princípio, Deus criou os céus e a terra. [revisão]", updatedGenesis1.Verses[0].Text);

    // Restaura o texto original para manter o container compartilhado consistente.
    var restoreResult = await command.ExecuteAsync(new IngestBibleCorpusRequest(document, DryRun: false));
    Assert.True(restoreResult.IsSuccess);
    Assert.Equal(1, restoreResult.Value.UpdatedChapters);
  }

  private static string LocateRealBibleJsonPath()
  {
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null)
    {
      var candidate = Path.Combine(dir.FullName, "docs", "data_fonts", "biblia-catolica.json");
      if (File.Exists(candidate))
      {
        return candidate;
      }

      dir = dir.Parent;
    }

    throw new FileNotFoundException("Arquivo docs/data_fonts/biblia-catolica.json não encontrado a partir do diretório de testes.");
  }

  private static BibleCorpusDocument CloneWithModifiedGenesisVerse1(BibleCorpusDocument original, string newVerse1Text)
  {
    var books = original.Books.Select(book =>
    {
      if (!string.Equals(book.Abbreviation, "Gn", StringComparison.OrdinalIgnoreCase))
      {
        return book;
      }

      var chapters = book.Chapters.Select(chapter =>
      {
        if (chapter.Number != 1)
        {
          return chapter;
        }

        var verses = chapter.Verses
          .Select(v => v.Number == 1 ? v with { Text = newVerse1Text } : v)
          .ToArray();
        return chapter with { Verses = verses };
      }).ToArray();

      return book with { Chapters = chapters };
    }).ToArray();

    return original with { Books = books };
  }
}
