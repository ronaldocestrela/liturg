using Liturg.Modules.Audio.Infrastructure.Tts;

namespace Liturg.Tests.Unit.Audio;

/// <summary>
/// Testes unitários para <see cref="NarrationTextChunker"/> (fatiamento natural em fronteiras de parágrafo/frase e extração de contexto).
/// </summary>
public sealed class NarrationTextChunkerTests
{
  [Fact]
  public void Split_returns_single_chunk_when_text_fits_within_limit()
  {
    const string text = "Salmo 22. O Senhor é o pastor que me conduz.";

    var chunks = NarrationTextChunker.Split(text, maxChunkCharacters: 100);

    Assert.Single(chunks);
    Assert.Equal(text, chunks[0]);
  }

  [Fact]
  public void Split_prefers_paragraph_and_sentence_boundaries_and_preserves_all_content()
  {
    var p1 = "Livro dos Salmos, capítulo 119. Felizes os que seguem um caminho perfeito e andam na lei do Senhor.";
    var p2 = "Felizes os que guardam os seus preceitos e o procuram de todo o coração! Eles não cometem iniquidade.";
    var p3 = "Vós promulgastes os vossos mandamentos para serem observados fielmente. Oxalá sejam firmes os meus passos.";
    var fullText = $"{p1}\n\n{p2}\n\n{p3}";

    var chunks = NarrationTextChunker.Split(fullText, maxChunkCharacters: 120);

    Assert.Equal(3, chunks.Count);
    Assert.All(chunks, c => Assert.InRange(c.Length, 1, 120));
    Assert.Equal(p1, chunks[0]);
    Assert.Equal(p2, chunks[1]);
    Assert.Equal(p3, chunks[2]);
  }

  [Fact]
  public void Split_handles_long_single_paragraph_by_splitting_on_sentences()
  {
    var sentences = Enumerable.Range(1, 20)
      .Select(i => $"Versículo número {i}, proclamado com serenidade e reverência na leitura bíblica.")
      .ToArray();
    var fullText = string.Join(' ', sentences);

    var chunks = NarrationTextChunker.Split(fullText, maxChunkCharacters: 250);

    Assert.True(chunks.Count > 1);
    Assert.All(chunks, c =>
    {
      Assert.InRange(c.Length, 1, 250);
      Assert.EndsWith(".", c);
    });
    Assert.Equal(fullText, string.Join(' ', chunks));
  }

  [Fact]
  public void Split_falls_back_to_hard_cut_for_token_without_whitespace()
  {
    var giantToken = new string('a', 250);

    var chunks = NarrationTextChunker.Split(giantToken, maxChunkCharacters: 100);

    Assert.Equal(3, chunks.Count);
    Assert.Equal(100, chunks[0].Length);
    Assert.Equal(100, chunks[1].Length);
    Assert.Equal(50, chunks[2].Length);
    Assert.Equal(giantToken, string.Concat(chunks));
  }

  [Fact]
  public void ExtractContextSuffix_and_Prefix_avoid_cutting_words()
  {
    const string text = "No princípio Deus criou o céu e a terra e disse faça-se a luz e a luz foi feita.";

    var suffix = NarrationTextChunker.ExtractContextSuffix(text, maxLength: 30);
    var prefix = NarrationTextChunker.ExtractContextPrefix(text, maxLength: 30);

    Assert.True(suffix.Length <= 30);
    Assert.True(prefix.Length <= 30);
    Assert.StartsWith("a luz", suffix);
    Assert.EndsWith("o céu", prefix);
  }
}
