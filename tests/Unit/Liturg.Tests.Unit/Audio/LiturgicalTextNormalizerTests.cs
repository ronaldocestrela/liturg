using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Audio.Domain.Normalization;
using Liturg.SharedKernel.Bible;

namespace Liturg.Tests.Unit.Audio;

/// <summary>
/// Testes unitários exaustivos do <see cref="LiturgicalTextNormalizer"/> (ADR-0055).
/// </summary>
public sealed class LiturgicalTextNormalizerTests
{
  private readonly LiturgicalTextNormalizer _normalizer = new();

  [Fact]
  public void NormalizeBibleChapter_builds_natural_header_and_strips_embedded_verse_numbers()
  {
    var result = _normalizer.NormalizeBibleChapter(
      "Gn",
      1,
      [
        "1 No princípio, Deus criou o céu e a terra.",
        "2. A terra estava sem forma e vazia.",
        "³ Disse Deus: Faça-se a luz."
      ]);

    Assert.True(result.IsSuccess);
    var text = result.Value.NormalizedText;
    Assert.StartsWith("Livro do Gênesis, capítulo 1.", text);
    Assert.Contains("No princípio, Deus criou o céu e a terra.", text);
    Assert.Contains("A terra estava sem forma e vazia.", text);
    Assert.Contains("Disse Deus: Faça-se a luz.", text);
    Assert.DoesNotContain("1 No", text);
    Assert.DoesNotContain("2.", text);
    Assert.DoesNotContain("³", text);
  }

  [Fact]
  public void NormalizeBibleChapter_supports_all_73_catholic_bible_books_by_abbreviation()
  {
    Assert.Equal(73, CatholicBibleCanon.Books.Count);

    foreach (var book in CatholicBibleCanon.Books)
    {
      var result = _normalizer.NormalizeBibleChapter(
        book.Abbreviation,
        1,
        ["1 Palavra do Senhor."]);

      Assert.True(result.IsSuccess, $"Falhou ao normalizar livro {book.CanonicalName} ({book.Abbreviation}).");
      Assert.Contains("Palavra do Senhor.", result.Value.NormalizedText);
      Assert.Equal(LiturgicalTextNormalizer.CurrentVersion, result.Value.NormalizerVersion);
    }
  }

  [Fact]
  public void NormalizeLiturgyReading_distinguishes_Job_from_John_and_expands_references()
  {
    var jobResult = _normalizer.NormalizeLiturgyReading(
      LiturgyAudioSectionKind.FirstReading,
      "Jó 1,1-5",
      null,
      "1 Havia na terra de Hus um homem chamado Jó.");

    Assert.True(jobResult.IsSuccess);
    Assert.StartsWith("Primeira Leitura.", jobResult.Value.NormalizedText);
    Assert.Contains("Jó", jobResult.Value.NormalizedText);
    Assert.DoesNotContain("João", jobResult.Value.NormalizedText);

    var johnResult = _normalizer.NormalizeLiturgyReading(
      LiturgyAudioSectionKind.Gospel,
      "Jo 1,1-14",
      null,
      "1 No princípio era a Palavra.");

    Assert.True(johnResult.IsSuccess);
    Assert.StartsWith("Evangelho.", johnResult.Value.NormalizedText);
    Assert.Contains("João", johnResult.Value.NormalizedText);
  }

  [Fact]
  public void NormalizeLiturgyReading_expands_numbered_epistles_and_second_reading()
  {
    var result = _normalizer.NormalizeLiturgyReading(
      LiturgyAudioSectionKind.SecondReading,
      "1Cor 13,1-13",
      null,
      "1 Ainda que eu falasse as línguas dos homens e dos anjos, 2 se não tiver caridade, nada sou.");

    Assert.True(result.IsSuccess);
    Assert.StartsWith("Segunda Leitura.", result.Value.NormalizedText);
    Assert.Contains("Primeira Carta aos Coríntios", result.Value.NormalizedText);
    Assert.Contains("capítulo 13", result.Value.NormalizedText);
    Assert.DoesNotContain("1Cor", result.Value.NormalizedText);
    Assert.DoesNotContain(" 2 se", result.Value.NormalizedText);
  }

  [Fact]
  public void NormalizeLiturgyPsalm_announces_psalm_and_places_refrain_at_start_and_between_stanzas()
  {
    var result = _normalizer.NormalizeLiturgyPsalm(
      "Sl 22(23)",
      "O Senhor é o pastor que me conduz; não me falta coisa alguma.",
      "Pelos prados e campinas verdejantes ele me leva a descansar.\n\nAinda que eu passe pelo vale tenebroso, nenhum mal eu temerei.");

    Assert.True(result.IsSuccess);
    var text = result.Value.NormalizedText;
    Assert.StartsWith("Salmo Responsorial.", text);
    Assert.Contains("Salmo 22.", text);
    var occurrences = text.Split("O Senhor é o pastor que me conduz; não me falta coisa alguma.").Length - 1;
    Assert.True(occurrences >= 2, $"Esperava refrão no início e após estrofes, encontrou {occurrences}.");
  }

  [Fact]
  public void ComputeContentHash_is_deterministic_and_invalidates_when_any_input_changes()
  {
    var hash1 = _normalizer.ComputeContentHash("Texto litúrgico.", "voice-a", "eleven_multilingual_v2", "v1");
    var hash2 = _normalizer.ComputeContentHash("Texto litúrgico.", "voice-a", "eleven_multilingual_v2", "v1");
    var diffText = _normalizer.ComputeContentHash("Outro texto.", "voice-a", "eleven_multilingual_v2", "v1");
    var diffVoice = _normalizer.ComputeContentHash("Texto litúrgico.", "voice-b", "eleven_multilingual_v2", "v1");
    var diffModel = _normalizer.ComputeContentHash("Texto litúrgico.", "voice-a", "eleven_flash_v2_5", "v1");
    var diffVersion = _normalizer.ComputeContentHash("Texto litúrgico.", "voice-a", "eleven_multilingual_v2", "v2");

    Assert.Equal(64, hash1.Length);
    Assert.Equal(hash1, hash2);
    Assert.NotEqual(hash1, diffText);
    Assert.NotEqual(hash1, diffVoice);
    Assert.NotEqual(hash1, diffModel);
    Assert.NotEqual(hash1, diffVersion);
  }

  [Fact]
  public void NormalizeLiturgyReading_strips_glued_and_inline_verse_numbers_from_body_while_keeping_header()
  {
    var result = _normalizer.NormalizeLiturgyReading(
      LiturgyAudioSectionKind.Gospel,
      "Mt 11,16-19",
      null,
      "16Naquele tempo, disse Jesus: 17«A quem hei de comparar?» Os que haviam se convertido 42eram perseverantes.43O temor apoderava-se de todos. 14aAssim diz o Senhor. 14b «Não temais.»");

    Assert.True(result.IsSuccess);
    var text = result.Value.NormalizedText;
    Assert.StartsWith("Evangelho.\n\nEvangelho segundo São Mateus, capítulo 11, versículos 16 a 19.", text);
    Assert.Contains(
      "Naquele tempo, disse Jesus: «A quem hei de comparar?» Os que haviam se convertido eram perseverantes. O temor apoderava-se de todos. Assim diz o Senhor. «Não temais.»",
      text);
    Assert.DoesNotContain("16Naquele", text);
    Assert.DoesNotContain("17«", text);
    Assert.DoesNotContain("42eram", text);
    Assert.DoesNotContain("43O", text);
    Assert.DoesNotContain("14a", text);
    Assert.DoesNotContain("14b", text);
  }

  [Fact]
  public void NormalizeLiturgyReading_preserves_ordinals_times_and_large_numbers_in_body()
  {
    var result = _normalizer.NormalizeLiturgyReading(
      LiturgyAudioSectionKind.FirstReading,
      "Ap 7,2-4",
      null,
      "4Havia 144.000 assinalados às 15h na 1ª vigília.");

    Assert.True(result.IsSuccess);
    var text = result.Value.NormalizedText;
    Assert.Contains("Havia 144.000 assinalados às 15h na 1ª vigília.", text);
    Assert.DoesNotContain("4Havia", text);
  }

  [Fact]
  public void NormalizeLiturgyPsalm_strips_embedded_verse_numbers_from_stanzas_and_refrain()
  {
    var result = _normalizer.NormalizeLiturgyPsalm(
      "Sl 121(122)",
      "1Que alegria, quando ouvi que me disseram.",
      "1Que alegria quando ouvi. 2Nossos pés já se detêm.\n\n3Jerusalém, cidade bem construída. 4Para lá sobem as tribos.");

    Assert.True(result.IsSuccess);
    var text = result.Value.NormalizedText;
    Assert.Contains("Que alegria, quando ouvi que me disseram.", text);
    Assert.Contains("Que alegria quando ouvi. Nossos pés já se detêm.", text);
    Assert.Contains("Jerusalém, cidade bem construída. Para lá sobem as tribos.", text);
    Assert.DoesNotContain("1Que", text);
    Assert.DoesNotContain("2Nossos", text);
    Assert.DoesNotContain("3Jerusalém", text);
    Assert.DoesNotContain("4Para", text);
  }

  [Fact]
  public void NormalizeBibleChapter_returns_failure_for_unknown_book_or_invalid_chapter()
  {
    var unknownBook = _normalizer.NormalizeBibleChapter("LivroInexistente", 1, ["Texto."]);
    Assert.True(unknownBook.IsFailure);
    Assert.Equal(AudioErrors.UnknownBibleBook.Code, unknownBook.Error.Code);

    var badChapter = _normalizer.NormalizeBibleChapter("Gn", 0, ["Texto."]);
    Assert.True(badChapter.IsFailure);
    Assert.Equal(AudioErrors.InvalidChapterNumber.Code, badChapter.Error.Code);
  }
}
