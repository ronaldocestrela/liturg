using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel;
using Liturg.SharedKernel.Bible;

namespace Liturg.Tests.Unit.Bible;

/// <summary>
/// Testes unitários para as entidades canônicas <see cref="BibleBook"/> e <see cref="BibleChapter"/>.
/// </summary>
public sealed class BibleEntitiesTests
{
  /// <summary>
  /// Garante que <see cref="BibleBook.Create"/> constrói um livro válido com os metadados canônicos esperados.
  /// </summary>
  [Fact]
  public void BibleBook_Create_succeeds_for_valid_canonical_book()
  {
    var result = BibleBook.Create(
      order: 1,
      abbreviation: "Gn",
      canonicalName: "Gênesis",
      testament: Testament.OldTestament,
      isDeuterocanonical: false,
      chapterCount: 50,
      verseCount: 1533);

    Assert.True(result.IsSuccess);
    Assert.Equal(1, result.Value.Order);
    Assert.Equal("Gn", result.Value.Abbreviation);
    Assert.Equal("Gênesis", result.Value.CanonicalName);
    Assert.Equal(Testament.OldTestament, result.Value.Testament);
    Assert.False(result.Value.IsDeuterocanonical);
    Assert.Equal(50, result.Value.ChapterCount);
    Assert.Equal(1533, result.Value.VerseCount);
  }

  /// <summary>
  /// Garante que <see cref="BibleBook.Create"/> retorna falha de validação para ordem ou contagens inválidas.
  /// </summary>
  [Theory]
  [InlineData(0, "Gn", "Gênesis", 50, 1533)]
  [InlineData(74, "Ap", "Apocalipse", 22, 404)]
  [InlineData(1, "", "Gênesis", 50, 1533)]
  [InlineData(1, "Gn", "", 50, 1533)]
  [InlineData(1, "Gn", "Gênesis", 0, 1533)]
  [InlineData(1, "Gn", "Gênesis", 50, 0)]
  public void BibleBook_Create_fails_for_invalid_arguments(
    int order,
    string abbreviation,
    string canonicalName,
    int chapterCount,
    int verseCount)
  {
    var result = BibleBook.Create(
      order,
      abbreviation,
      canonicalName,
      Testament.OldTestament,
      isDeuterocanonical: false,
      chapterCount,
      verseCount);

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.Validation, result.Error.ErrorType);
  }

  /// <summary>
  /// Garante que <see cref="BibleChapter.Create"/> calcula <see cref="BibleChapter.ContentHash"/> de forma determinística
  /// e preserva uma coleção imutável de versículos.
  /// </summary>
  [Fact]
  public void BibleChapter_Create_computes_deterministic_hash_and_exposes_immutable_verses()
  {
    var inputVerses = new List<BibleVerse>
    {
      new(1, "No princípio, Deus criou os céus e a terra."),
      new(2, "A terra estava informe e vazia.")
    };

    var first = BibleChapter.Create(
      canonicalIndex: 1,
      bookOrder: 1,
      bookAbbreviation: "Gn",
      bookName: "Gênesis",
      chapterNumber: 1,
      corpusVersion: "biblia-salve-rainha-v1",
      translationName: "Bíblia Sagrada Católica (Edição D)",
      verses: inputVerses);

    // Mutar a lista original não deve afetar o capítulo criado.
    inputVerses.Add(new BibleVerse(3, "Alteração externa"));

    var second = BibleChapter.Create(
      canonicalIndex: 1,
      bookOrder: 1,
      bookAbbreviation: "Gn",
      bookName: "Gênesis",
      chapterNumber: 1,
      corpusVersion: "biblia-salve-rainha-v1",
      translationName: "Bíblia Sagrada Católica (Edição D)",
      verses:
      [
        new BibleVerse(1, "No princípio, Deus criou os céus e a terra."),
        new BibleVerse(2, "A terra estava informe e vazia.")
      ]);

    var modified = BibleChapter.Create(
      canonicalIndex: 1,
      bookOrder: 1,
      bookAbbreviation: "Gn",
      bookName: "Gênesis",
      chapterNumber: 1,
      corpusVersion: "biblia-salve-rainha-v1",
      translationName: "Bíblia Sagrada Católica (Edição D)",
      verses:
      [
        new BibleVerse(1, "No princípio, Deus criou o céu e a terra."),
        new BibleVerse(2, "A terra estava informe e vazia.")
      ]);

    Assert.True(first.IsSuccess);
    Assert.True(second.IsSuccess);
    Assert.True(modified.IsSuccess);
    Assert.Equal(2, first.Value.VerseCount);
    Assert.Equal(2, first.Value.Verses.Count);
    Assert.Equal(64, first.Value.ContentHash.Length);
    Assert.Equal(first.Value.ContentHash, second.Value.ContentHash);
    Assert.NotEqual(first.Value.ContentHash, modified.Value.ContentHash);
  }

  /// <summary>
  /// Garante que <see cref="BibleChapter.Create"/> rejeita capítulos sem versículos ou com versículos inválidos.
  /// </summary>
  [Fact]
  public void BibleChapter_Create_fails_for_empty_or_invalid_verses()
  {
    var empty = BibleChapter.Create(1, 1, "Gn", "Gênesis", 1, "v1", "Edição D", []);
    var blankVerse = BibleChapter.Create(1, 1, "Gn", "Gênesis", 1, "v1", "Edição D", [new BibleVerse(1, "   ")]);
    var nonPositiveVerse = BibleChapter.Create(1, 1, "Gn", "Gênesis", 1, "v1", "Edição D", [new BibleVerse(0, "Texto")]);

    Assert.True(empty.IsFailure);
    Assert.True(blankVerse.IsFailure);
    Assert.True(nonPositiveVerse.IsFailure);
  }
}
