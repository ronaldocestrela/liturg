using System.Text;
using Liturg.Modules.Bible.Application;
using Liturg.Modules.Bible.Application.Ingestion;
using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Tests.Unit.Bible;

/// <summary>
/// Testes unitários TDD para a deserialização tolerante a BOM e ingestão idempotente via <see cref="IngestBibleCorpusCommand"/>.
/// </summary>
public sealed class IngestBibleCorpusCommandTests
{
  /// <summary>
  /// Garante que o arquivo real <c>docs/data_fonts/biblia-catolica.json</c> (com UTF-8 BOM) é deserializado,
  /// reordenado canonicamente (1..73 e 1..1301) e ingerido de forma idempotente.
  /// </summary>
  [Fact]
  public async Task ExecuteAsync_ingests_real_bible_json_canonically_and_is_idempotent()
  {
    var jsonPath = BibleReadingPlanSchedulerTests.FindRepositoryFile("docs/data_fonts/biblia-catolica.json");
    var bytes = await File.ReadAllBytesAsync(jsonPath);

    // Confirma presença do UTF-8 BOM no arquivo real.
    Assert.True(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);

    var docResult = BibleCorpusJsonSerializer.Deserialize(bytes);
    Assert.True(docResult.IsSuccess);

    var repository = new InMemoryBibleIngestionRepository();
    var command = new IngestBibleCorpusCommand(repository);

    // 1ª execução: insere todos os 73 livros e 1.301 capítulos.
    var firstRun = await command.ExecuteAsync(new IngestBibleCorpusRequest(docResult.Value, DryRun: false));

    Assert.True(firstRun.IsSuccess);
    Assert.False(firstRun.Value.DryRun);
    Assert.Equal("biblia-salve-rainha-v1", firstRun.Value.CorpusVersion);
    Assert.Equal("Bíblia Sagrada Católica (Edição D)", firstRun.Value.TranslationName);
    Assert.Equal(BibleModule.ExpectedBookCount, firstRun.Value.TotalBooks);
    Assert.Equal(BibleModule.ExpectedChapterCount, firstRun.Value.TotalChapters);
    Assert.Equal(BibleModule.ExpectedVerseCount, firstRun.Value.TotalVerses);
    Assert.Equal(BibleModule.ExpectedChapterCount, firstRun.Value.InsertedChapters);
    Assert.Equal(0, firstRun.Value.UpdatedChapters);
    Assert.Equal(0, firstRun.Value.SkippedUnchangedChapters);
    Assert.Equal(1, repository.UpsertBooksCalls);
    Assert.Equal(1, repository.UpsertChaptersCalls);

    // Verifica ordenação canônica rigorosa: Gênesis (1) a Apocalipse (73) e CanonicalIndex 1..1301.
    Assert.Equal(73, repository.Books.Count);
    Assert.Equal("Gn", repository.Books[0].Abbreviation);
    Assert.Equal(1, repository.Books[0].Order);
    Assert.Equal("Ap", repository.Books[^1].Abbreviation);
    Assert.Equal(73, repository.Books[^1].Order);
    Assert.Equal(Enumerable.Range(1, 73).ToArray(), repository.Books.Select(b => b.Order).ToArray());

    Assert.Equal(1301, repository.Chapters.Count);
    Assert.Equal(
      Enumerable.Range(1, 1301).ToArray(),
      repository.Chapters.Keys.OrderBy(k => k).ToArray());
    Assert.Equal("Gn", repository.Chapters[1].BookAbbreviation);
    Assert.Equal(1, repository.Chapters[1].ChapterNumber);
    Assert.Equal("Ap", repository.Chapters[1301].BookAbbreviation);

    // 2ª execução idempotente: nenhum capítulo deve ser regravado.
    var secondRun = await command.ExecuteAsync(new IngestBibleCorpusRequest(docResult.Value, DryRun: false));

    Assert.True(secondRun.IsSuccess);
    Assert.Equal(0, secondRun.Value.InsertedChapters);
    Assert.Equal(0, secondRun.Value.UpdatedChapters);
    Assert.Equal(BibleModule.ExpectedChapterCount, secondRun.Value.SkippedUnchangedChapters);
    Assert.Equal(1, repository.UpsertChaptersCalls);
  }

  /// <summary>
  /// Garante que o modo <c>DryRun</c> valida o corpus e calcula exatamente o que seria inserido/atualizado/pulado
  /// sem realizar escritas no repositório.
  /// </summary>
  [Fact]
  public async Task ExecuteAsync_dry_run_computes_report_without_persisting()
  {
    var jsonPath = BibleReadingPlanSchedulerTests.FindRepositoryFile("docs/data_fonts/biblia-catolica.json");
    await using var stream = File.OpenRead(jsonPath);
    var docResult = await BibleCorpusJsonSerializer.DeserializeAsync(stream);
    Assert.True(docResult.IsSuccess);

    var repository = new InMemoryBibleIngestionRepository();
    var command = new IngestBibleCorpusCommand(repository);

    var dryRun = await command.ExecuteAsync(new IngestBibleCorpusRequest(docResult.Value, DryRun: true));

    Assert.True(dryRun.IsSuccess);
    Assert.True(dryRun.Value.DryRun);
    Assert.Equal(BibleModule.ExpectedBookCount, dryRun.Value.TotalBooks);
    Assert.Equal(BibleModule.ExpectedChapterCount, dryRun.Value.TotalChapters);
    Assert.Equal(BibleModule.ExpectedVerseCount, dryRun.Value.TotalVerses);
    Assert.Equal(BibleModule.ExpectedChapterCount, dryRun.Value.InsertedChapters);
    Assert.Equal(0, dryRun.Value.UpdatedChapters);
    Assert.Equal(0, dryRun.Value.SkippedUnchangedChapters);
    Assert.Equal(0, repository.UpsertBooksCalls);
    Assert.Equal(0, repository.UpsertChaptersCalls);
  }

  /// <summary>
  /// Garante que, ao alterar o texto de um único capítulo após a ingestão inicial,
  /// apenas esse capítulo é atualizado e os demais 1.300 são pulados.
  /// </summary>
  [Fact]
  public async Task ExecuteAsync_updates_only_modified_chapters_based_on_content_hash()
  {
    var jsonPath = BibleReadingPlanSchedulerTests.FindRepositoryFile("docs/data_fonts/biblia-catolica.json");
    var bytes = await File.ReadAllBytesAsync(jsonPath);
    var originalDoc = BibleCorpusJsonSerializer.Deserialize(bytes).Value;

    var repository = new InMemoryBibleIngestionRepository();
    var command = new IngestBibleCorpusCommand(repository);

    var initial = await command.ExecuteAsync(new IngestBibleCorpusRequest(originalDoc, DryRun: false));
    Assert.True(initial.IsSuccess);

    // Modifica o 1º versículo do 1º capítulo de Gênesis.
    var modifiedBooks = originalDoc.Books.Select(b =>
    {
      if (!string.Equals(b.Abbreviation, "Gn", StringComparison.OrdinalIgnoreCase))
      {
        return b;
      }

      var modifiedChapters = b.Chapters.Select(c =>
      {
        if (c.Number != 1)
        {
          return c;
        }

        var modifiedVerses = c.Verses.Select((v, idx) =>
          idx == 0 ? v with { Text = v.Text + " (revisado)" } : v).ToArray();
        return c with { Verses = modifiedVerses };
      }).ToArray();

      return b with { Chapters = modifiedChapters };
    }).ToArray();

    var modifiedDoc = originalDoc with { Books = modifiedBooks };
    var updateRun = await command.ExecuteAsync(new IngestBibleCorpusRequest(modifiedDoc, DryRun: false));

    Assert.True(updateRun.IsSuccess);
    Assert.Equal(0, updateRun.Value.InsertedChapters);
    Assert.Equal(1, updateRun.Value.UpdatedChapters);
    Assert.Equal(1300, updateRun.Value.SkippedUnchangedChapters);
    Assert.Equal(2, repository.UpsertChaptersCalls);
    Assert.Contains("(revisado)", repository.Chapters[1].Verses[0].Text);
  }

  /// <summary>
  /// Garante que falhas estruturais (livros faltantes, abreviação desconhecida, livro duplicado,
  /// capítulo vazio ou versão inválida) retornam <see cref="Result{T}"/> com <see cref="ErrorType.Validation"/>.
  /// </summary>
  [Fact]
  public async Task ExecuteAsync_returns_validation_failures_for_malformed_corpora()
  {
    var repository = new InMemoryBibleIngestionRepository();
    var command = new IngestBibleCorpusCommand(repository);

    var emptyVersion = new BibleCorpusDocument("", "Tradução", null, []);
    var missingBooks = new BibleCorpusDocument("v1", "Tradução", null, [
      new BibleBookDocument("Gn", [new BibleChapterDocument(1, [new BibleVerseDocument(1, "Texto")])])
    ]);
    var unknownBook = new BibleCorpusDocument("v1", "Tradução", null, [
      new BibleBookDocument("Inexistente", [new BibleChapterDocument(1, [new BibleVerseDocument(1, "Texto")])])
    ]);
    var duplicateBook = new BibleCorpusDocument("v1", "Tradução", null, [
      new BibleBookDocument("Gn", [new BibleChapterDocument(1, [new BibleVerseDocument(1, "Texto")])]),
      new BibleBookDocument("Gênesis", [new BibleChapterDocument(1, [new BibleVerseDocument(1, "Texto")])])
    ]);
    var emptyChapter = new BibleCorpusDocument("v1", "Tradução", null, [
      new BibleBookDocument("Gn", [new BibleChapterDocument(1, [])])
    ]);

    Assert.True((await command.ExecuteAsync(new IngestBibleCorpusRequest(emptyVersion))).IsFailure);
    Assert.True((await command.ExecuteAsync(new IngestBibleCorpusRequest(missingBooks))).IsFailure);
    Assert.True((await command.ExecuteAsync(new IngestBibleCorpusRequest(unknownBook))).IsFailure);
    Assert.True((await command.ExecuteAsync(new IngestBibleCorpusRequest(duplicateBook))).IsFailure);
    Assert.True((await command.ExecuteAsync(new IngestBibleCorpusRequest(emptyChapter))).IsFailure);
  }

  /// <summary>
  /// Garante que JSON inválido na deserialização retorna <see cref="Result{T}"/> de falha sem lançar exceção.
  /// </summary>
  [Fact]
  public void BibleCorpusJsonSerializer_returns_failure_for_invalid_json()
  {
    var invalidBytes = Encoding.UTF8.GetBytes("{ invalid json");
    var result = BibleCorpusJsonSerializer.Deserialize(invalidBytes);

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.Validation, result.Error.ErrorType);
  }

  /// <summary>
  /// Garante que <see cref="BibleApplicationServiceCollectionExtensions.AddBibleApplication"/> registra
  /// <see cref="IngestBibleCorpusCommand"/> no container de DI.
  /// </summary>
  [Fact]
  public void AddBibleApplication_registers_IngestBibleCorpusCommand()
  {
    var services = new ServiceCollection();
    services.AddSingleton<IBibleIngestionRepository>(new InMemoryBibleIngestionRepository());
    services.AddBibleApplication();

    using var provider = services.BuildServiceProvider();
    var command = provider.GetService<IngestBibleCorpusCommand>();

    Assert.NotNull(command);
  }

  private sealed class InMemoryBibleIngestionRepository : IBibleIngestionRepository
  {
    public List<BibleBook> Books { get; } = [];
    public Dictionary<int, BibleChapter> Chapters { get; } = [];
    public int UpsertBooksCalls { get; private set; }
    public int UpsertChaptersCalls { get; private set; }

    public Task<IReadOnlyDictionary<int, string>> GetExistingChapterHashesAsync(
      CancellationToken cancellationToken = default)
    {
      IReadOnlyDictionary<int, string> hashes = Chapters.ToDictionary(
        kvp => kvp.Key,
        kvp => kvp.Value.ContentHash);
      return Task.FromResult(hashes);
    }

    public Task<Result<int>> UpsertBooksAsync(
      IReadOnlyList<BibleBook> books,
      CancellationToken cancellationToken = default)
    {
      UpsertBooksCalls++;
      Books.Clear();
      Books.AddRange(books.OrderBy(b => b.Order));
      return Task.FromResult(Result.Success(books.Count));
    }

    public Task<Result<int>> UpsertChaptersAsync(
      IReadOnlyList<BibleChapter> chapters,
      CancellationToken cancellationToken = default)
    {
      UpsertChaptersCalls++;
      foreach (var chapter in chapters)
      {
        Chapters[chapter.CanonicalIndex] = chapter;
      }

      return Task.FromResult(Result.Success(chapters.Count));
    }

    public Task<int> CountChaptersAsync(CancellationToken cancellationToken = default) =>
      Task.FromResult(Chapters.Count);
  }
}
