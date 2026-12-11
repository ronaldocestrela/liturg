using Liturg.Modules.Assistant.Domain.Knowledge;

namespace Liturg.Tests.Unit.Assistant;

/// <summary>
/// Valida a extração de referências canônicas do CIC e da Bíblia Católica em perguntas naturais.
/// </summary>
public sealed class CanonicalReferenceParserTests
{
  [Theory]
  [InlineData("O que diz o CIC 1324 sobre a Eucaristia?", 1324, 1324)]
  [InlineData("Explique CIC, n. 1416.", 1416, 1416)]
  [InlineData("Segundo o Catecismo § 2742, como devemos orar?", 2742, 2742)]
  [InlineData("Leia os parágrafos CIC 1324-1327.", 1324, 1327)]
  public void Parse_extracts_catechism_references(string query, int expectedStart, int expectedEnd)
  {
    var parsed = CanonicalReferenceParser.Parse(query);

    var cic = Assert.Single(parsed.CatechismReferences);
    Assert.Equal(expectedStart, cic.StartParagraph);
    Assert.Equal(expectedEnd, cic.EndParagraph);
  }

  [Theory]
  [InlineData("O que significa Jo 6,51-58?", "Jo", 6, 51, 58)]
  [InlineData("Explique Mateus 16,18 sobre Pedro.", "Mt", 16, 18, 18)]
  [InlineData("Qual o contexto de 2 Macabeus 12,46?", "2Mc", 12, 46, 46)]
  [InlineData("O que ensina 1Cor 13:4-7 sobre a caridade?", "1Cor", 13, 4, 7)]
  [InlineData("Fale sobre o Salmo 23.", "Sl", 23, null, null)]
  public void Parse_extracts_bible_references(
    string query,
    string expectedAbbr,
    int expectedChapter,
    int? expectedStart,
    int? expectedEnd)
  {
    var parsed = CanonicalReferenceParser.Parse(query);

    var bible = Assert.Single(parsed.BibleReferences);
    Assert.Equal(expectedAbbr, bible.BookAbbreviation);
    Assert.Equal(expectedChapter, bible.Chapter);
    Assert.Equal(expectedStart, bible.VerseStart);
    Assert.Equal(expectedEnd, bible.VerseEnd);
  }

  [Fact]
  public void Parse_extracts_both_catechism_and_bible_references_in_same_question()
  {
    var parsed = CanonicalReferenceParser.Parse("Compare CIC 1324 com Jo 6,51-58.");

    Assert.Single(parsed.CatechismReferences);
    Assert.Single(parsed.BibleReferences);
    Assert.Equal(1324, parsed.CatechismReferences[0].StartParagraph);
    Assert.Equal("Jo", parsed.BibleReferences[0].BookAbbreviation);
  }

  [Fact]
  public void Parse_returns_empty_when_no_canonical_reference_is_present()
  {
    var parsed = CanonicalReferenceParser.Parse("Qual é o sentido da Eucaristia na vida cristã?");

    Assert.Empty(parsed.CatechismReferences);
    Assert.Empty(parsed.BibleReferences);
    Assert.False(parsed.HasAny);
  }
}
