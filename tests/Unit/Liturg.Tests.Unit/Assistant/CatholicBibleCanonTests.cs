using Liturg.Modules.Assistant.Domain.Knowledge;

namespace Liturg.Tests.Unit.Assistant;

/// <summary>
/// Valida o catálogo canônico dos 73 livros da Bíblia Católica Apostólica Romana.
/// </summary>
public sealed class CatholicBibleCanonTests
{
  [Fact]
  public void Canon_contains_exactly_73_catholic_books_with_46_old_and_27_new_testament()
  {
    Assert.Equal(73, CatholicBibleCanon.Books.Count);
    Assert.Equal(46, CatholicBibleCanon.Books.Count(b => b.Testament == Testament.OldTestament));
    Assert.Equal(27, CatholicBibleCanon.Books.Count(b => b.Testament == Testament.NewTestament));
  }

  [Theory]
  [InlineData("Tb", "Tobias")]
  [InlineData("Jt", "Judite")]
  [InlineData("1Mc", "1 Macabeus")]
  [InlineData("2Mc", "2 Macabeus")]
  [InlineData("Sb", "Sabedoria")]
  [InlineData("Eclo", "Eclesiástico")]
  [InlineData("Br", "Baruc")]
  public void Canon_includes_all_seven_deuterocanonical_books(string abbreviation, string expectedName)
  {
    var found = CatholicBibleCanon.TryResolve(abbreviation, out var book);

    Assert.True(found);
    Assert.NotNull(book);
    Assert.Equal(expectedName, book!.CanonicalName);
    Assert.Equal(Testament.OldTestament, book.Testament);
  }

  [Theory]
  [InlineData("Jo", "Jo")]
  [InlineData("João", "Jo")]
  [InlineData("joao", "Jo")]
  [InlineData("Mateus", "Mt")]
  [InlineData("1Cor", "1Cor")]
  [InlineData("1 Coríntios", "1Cor")]
  [InlineData("2 Macabeus", "2Mc")]
  [InlineData("Salmos", "Sl")]
  [InlineData("Eclesiástico", "Eclo")]
  [InlineData("Sirácida", "Eclo")]
  public void TryResolve_matches_abbreviations_and_portuguese_names_case_and_accent_insensitively(
    string input,
    string expectedAbbreviation)
  {
    var found = CatholicBibleCanon.TryResolve(input, out var book);

    Assert.True(found);
    Assert.NotNull(book);
    Assert.Equal(expectedAbbreviation, book!.Abbreviation);
  }

  [Fact]
  public void TryResolve_returns_false_for_unknown_book()
  {
    Assert.False(CatholicBibleCanon.TryResolve("LivroInexistente", out _));
  }
}
