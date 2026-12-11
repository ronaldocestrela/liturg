using Liturg.Modules.Assistant.Domain.Knowledge;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Assistant;

/// <summary>
/// Valida o chunking estruturado do Catecismo da Igreja Católica (CIC §§ 1–2865).
/// </summary>
public sealed class CatechismChunkerTests
{
  [Fact]
  public void Chunk_creates_one_chunk_per_paragraph_preserving_hierarchy_and_canonical_reference()
  {
    var paragraphs = new[]
    {
      new CatechismParagraphInput(
        1324,
        "Segunda Parte: A Celebração do Mistério Cristão",
        "Segunda Seção: Os Sete Sacramentos da Igreja",
        "Capítulo Primeiro: Os Sacramentos da Iniciação Cristã",
        "Artigo 3: O Sacramento da Eucaristia",
        "A Eucaristia é fonte e ápice de toda a vida cristã."),
      new CatechismParagraphInput(
        1416,
        "Segunda Parte: A Celebração do Mistério Cristão",
        "Segunda Seção: Os Sete Sacramentos da Igreja",
        "Capítulo Primeiro: Os Sacramentos da Iniciação Cristã",
        "Artigo 3: O Sacramento da Eucaristia",
        "A comunhão com o Corpo e o Sangue de Cristo aumenta a união do comungante com o Senhor.")
    };

    var result = CatechismChunker.Chunk("cic-v1", paragraphs);

    Assert.True(result.IsSuccess);
    Assert.Equal(2, result.Value.Count);

    var first = result.Value[0];
    Assert.Equal(KnowledgeSourceType.Catechism, first.SourceType);
    Assert.Equal("CIC, n. 1324", first.CanonicalReference);
    Assert.Equal("cic:1324", first.ChunkKey);
    Assert.Equal(1324, first.ParagraphNumber);
    Assert.Equal("Segunda Parte: A Celebração do Mistério Cristão", first.PartTitle);
    Assert.Equal("Artigo 3: O Sacramento da Eucaristia", first.ArticleTitle);
    Assert.False(string.IsNullOrWhiteSpace(first.ContentHash));
  }

  [Fact]
  public void Chunk_produces_deterministic_content_hash_for_equivalent_whitespace()
  {
    var a = CatechismChunker.Chunk(
      "cic-v1",
      [new CatechismParagraphInput(1, "Parte I", null, null, null, "Deus, infinitamente perfeito.")]);
    var b = CatechismChunker.Chunk(
      "cic-v1",
      [new CatechismParagraphInput(1, "Parte I", null, null, null, "  Deus,   infinitamente\n perfeito. ")]);

    Assert.True(a.IsSuccess);
    Assert.True(b.IsSuccess);
    Assert.Equal(a.Value[0].ContentHash, b.Value[0].ContentHash);
  }

  [Theory]
  [InlineData(0)]
  [InlineData(-5)]
  [InlineData(2866)]
  public void Chunk_fails_when_paragraph_number_is_outside_official_cic_range(int invalidNumber)
  {
    var result = CatechismChunker.Chunk(
      "cic-v1",
      [new CatechismParagraphInput(invalidNumber, null, null, null, null, "Texto válido.")]);

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.Validation, result.Error.ErrorType);
  }

  [Fact]
  public void Chunk_fails_when_duplicate_paragraph_numbers_exist()
  {
    var result = CatechismChunker.Chunk(
      "cic-v1",
      [
        new CatechismParagraphInput(1324, null, null, null, null, "Primeiro texto."),
        new CatechismParagraphInput(1324, null, null, null, null, "Texto duplicado.")
      ]);

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.Validation, result.Error.ErrorType);
  }

  [Fact]
  public void Chunk_fails_when_paragraph_text_is_empty()
  {
    var result = CatechismChunker.Chunk(
      "cic-v1",
      [new CatechismParagraphInput(10, null, null, null, null, "   ")]);

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.Validation, result.Error.ErrorType);
  }
}
