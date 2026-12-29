using Liturg.Modules.Assistant.Domain.Knowledge;
using Liturg.SharedKernel;
using Liturg.SharedKernel.Bible;

namespace Liturg.Tests.Unit.Assistant;

/// <summary>
/// Valida o chunking estruturado em janelas de versículos da Bíblia Católica.
/// </summary>
public sealed class BibleChunkerTests
{
  [Fact]
  public void Chunk_groups_verses_in_sliding_windows_within_same_chapter_without_splitting_verses()
  {
    var options = BibleChunkingOptions.Create(windowSize: 6, overlap: 2).Value;
    var verses = Enumerable.Range(1, 10)
      .Select(v => new BibleVerseInput(v, $"Texto completo do versículo {v}."))
      .ToArray();

    var books = new[]
    {
      new BibleBookInput(
        "Jo",
        [
          new BibleChapterInput(6, verses),
          new BibleChapterInput(7, [new BibleVerseInput(1, "Depois disso, Jesus percorria a Galileia.")])
        ])
    };

    var result = BibleChunker.Chunk("biblia-v1", books, options);

    Assert.True(result.IsSuccess);
    // Capítulo 6 com 10 versículos, janela 6, overlap 2 (passo 4): [1-6], [5-10] -> 2 chunks.
    // Capítulo 7 com 1 versículo -> 1 chunk [1-1]. Total = 3.
    Assert.Equal(3, result.Value.Count);

    Assert.Equal("Jo 6,1-6", result.Value[0].CanonicalReference);
    Assert.Equal(1, result.Value[0].VerseStart);
    Assert.Equal(6, result.Value[0].VerseEnd);
    Assert.Contains("Texto completo do versículo 6.", result.Value[0].Content);

    Assert.Equal("Jo 6,5-10", result.Value[1].CanonicalReference);
    Assert.Equal(5, result.Value[1].VerseStart);
    Assert.Equal(10, result.Value[1].VerseEnd);
    Assert.Contains("Texto completo do versículo 5.", result.Value[1].Content);
    Assert.Contains("Texto completo do versículo 10.", result.Value[1].Content);

    Assert.Equal("Jo 7,1", result.Value[2].CanonicalReference);
    Assert.Equal(7, result.Value[2].Chapter);
    Assert.Equal(1, result.Value[2].VerseStart);
    Assert.Equal(1, result.Value[2].VerseEnd);
  }

  [Fact]
  public void Chunk_preserves_deuterocanonical_book_metadata()
  {
    var options = BibleChunkingOptions.Default;
    var books = new[]
    {
      new BibleBookInput(
        "2Mc",
        [
          new BibleChapterInput(
            12,
            [new BibleVerseInput(46, "Eis por que ele mandou oferecer esse sacrifício expiatório pelos mortos.")])
        ])
    };

    var result = BibleChunker.Chunk("biblia-v1", books, options);

    Assert.True(result.IsSuccess);
    var chunk = Assert.Single(result.Value);
    Assert.Equal(KnowledgeSourceType.Bible, chunk.SourceType);
    Assert.Equal(Testament.OldTestament, chunk.Testament);
    Assert.Equal("2 Macabeus", chunk.BookName);
    Assert.Equal("2Mc", chunk.BookAbbreviation);
    Assert.Equal("2Mc 12,46", chunk.CanonicalReference);
  }

  [Fact]
  public void Chunk_fails_for_non_canonical_book()
  {
    var books = new[]
    {
      new BibleBookInput("ApocrifoX", [new BibleChapterInput(1, [new BibleVerseInput(1, "Texto.")])])
    };

    var result = BibleChunker.Chunk("biblia-v1", books, BibleChunkingOptions.Default);

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.Validation, result.Error.ErrorType);
  }

  [Theory]
  [InlineData(3, 1)]
  [InlineData(9, 2)]
  [InlineData(6, 0)]
  [InlineData(6, 3)]
  public void BibleChunkingOptions_rejects_values_outside_adr_0033_bounds(int windowSize, int overlap)
  {
    var result = BibleChunkingOptions.Create(windowSize, overlap);

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.Validation, result.Error.ErrorType);
  }
}
