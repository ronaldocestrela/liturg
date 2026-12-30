using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Liturg.SharedKernel;
using Liturg.SharedKernel.Bible;

namespace Liturg.Modules.Audio.Domain.Normalization;

/// <summary>
/// Resultado da normalização de um texto litúrgico ou bíblico pronto para síntese TTS (ADR-0055).
/// </summary>
/// <param name="NormalizedText">Texto normalizado em Português do Brasil para leitura natural.</param>
/// <param name="CharacterCount">Quantidade exata de caracteres do texto normalizado.</param>
/// <param name="NormalizerVersion">Versão semântica do algoritmo de normalização aplicada.</param>
public sealed record NormalizedNarrationText(
  string NormalizedText,
  int CharacterCount,
  string NormalizerVersion);

/// <summary>
/// Normalizador puro de textos bíblicos e da Liturgia da Palavra para narração em áudio natural e cache determinístico (ADR-0055).
/// </summary>
public sealed partial class LiturgicalTextNormalizer
{
  /// <summary>
  /// Versão semântica atual do normalizador; alterações que mudem o texto falado devem incrementar esta constante.
  /// </summary>
  public const string CurrentVersion = "v1";

  private static readonly IReadOnlyDictionary<int, string> SpokenBookNamesByOrder = new Dictionary<int, string>
  {
    [1] = "Livro do Gênesis",
    [2] = "Livro do Êxodo",
    [3] = "Livro do Levítico",
    [4] = "Livro dos Números",
    [5] = "Livro do Deuteronômio",
    [6] = "Livro de Josué",
    [7] = "Livro dos Juízes",
    [8] = "Livro de Rute",
    [9] = "Primeiro Livro de Samuel",
    [10] = "Segundo Livro de Samuel",
    [11] = "Primeiro Livro dos Reis",
    [12] = "Segundo Livro dos Reis",
    [13] = "Primeiro Livro das Crônicas",
    [14] = "Segundo Livro das Crônicas",
    [15] = "Livro de Esdras",
    [16] = "Livro de Neemias",
    [17] = "Livro de Tobias",
    [18] = "Livro de Judite",
    [19] = "Livro de Ester",
    [20] = "Primeiro Livro dos Macabeus",
    [21] = "Segundo Livro dos Macabeus",
    [22] = "Livro de Jó",
    [23] = "Livro dos Salmos",
    [24] = "Livro dos Provérbios",
    [25] = "Livro do Eclesiastes",
    [26] = "Cântico dos Cânticos",
    [27] = "Livro da Sabedoria",
    [28] = "Livro do Eclesiástico",
    [29] = "Profecia de Isaías",
    [30] = "Profecia de Jeremias",
    [31] = "Livro das Lamentações",
    [32] = "Profecia de Baruc",
    [33] = "Profecia de Ezequiel",
    [34] = "Profecia de Daniel",
    [35] = "Profecia de Oseias",
    [36] = "Profecia de Joel",
    [37] = "Profecia de Amós",
    [38] = "Profecia de Abdias",
    [39] = "Profecia de Jonas",
    [40] = "Profecia de Miqueias",
    [41] = "Profecia de Naum",
    [42] = "Profecia de Habacuc",
    [43] = "Profecia de Sofonias",
    [44] = "Profecia de Ageu",
    [45] = "Profecia de Zacarias",
    [46] = "Profecia de Malaquias",
    [47] = "Evangelho segundo São Mateus",
    [48] = "Evangelho segundo São Marcos",
    [49] = "Evangelho segundo São Lucas",
    [50] = "Evangelho segundo São João",
    [51] = "Atos dos Apóstolos",
    [52] = "Carta aos Romanos",
    [53] = "Primeira Carta aos Coríntios",
    [54] = "Segunda Carta aos Coríntios",
    [55] = "Carta aos Gálatas",
    [56] = "Carta aos Efésios",
    [57] = "Carta aos Filipenses",
    [58] = "Carta aos Colossenses",
    [59] = "Primeira Carta aos Tessalonicenses",
    [60] = "Segunda Carta aos Tessalonicenses",
    [61] = "Primeira Carta a Timóteo",
    [62] = "Segunda Carta a Timóteo",
    [63] = "Carta a Tito",
    [64] = "Carta a Filemon",
    [65] = "Carta aos Hebreus",
    [66] = "Carta de São Tiago",
    [67] = "Primeira Carta de São Pedro",
    [68] = "Segunda Carta de São Pedro",
    [69] = "Primeira Carta de São João",
    [70] = "Segunda Carta de São João",
    [71] = "Terceira Carta de São João",
    [72] = "Carta de São Judas",
    [73] = "Livro do Apocalipse"
  };

  /// <summary>
  /// Normaliza um capítulo canônico da Bíblia com cabeçalho falado natural, remoção de números de versículos e pontuação limpa.
  /// </summary>
  /// <param name="bookNameOrAbbreviation">Nome canônico, abreviação CNBB ou alias de um dos 73 livros católicos.</param>
  /// <param name="chapterNumber">Número do capítulo (maior que zero).</param>
  /// <param name="verses">Lista ordenada de textos de versículos do capítulo.</param>
  /// <returns><see cref="Result{T}"/> com o texto normalizado ou erro de validação.</returns>
  public Result<NormalizedNarrationText> NormalizeBibleChapter(
    string bookNameOrAbbreviation,
    int chapterNumber,
    IReadOnlyList<string> verses)
  {
    if (!CatholicBibleCanon.TryResolve(bookNameOrAbbreviation, out var book) || book is null)
    {
      return Result.Failure<NormalizedNarrationText>(AudioErrors.UnknownBibleBook);
    }

    if (chapterNumber <= 0)
    {
      return Result.Failure<NormalizedNarrationText>(AudioErrors.InvalidChapterNumber);
    }

    if (verses is null || verses.Count == 0)
    {
      return Result.Failure<NormalizedNarrationText>(AudioErrors.InvalidNarrationInput);
    }

    var cleanedVerses = new List<string>(verses.Count);
    foreach (var verse in verses)
    {
      var cleaned = CleanNarrationBody(verse);
      if (!string.IsNullOrWhiteSpace(cleaned))
      {
        cleanedVerses.Add(EnsureTerminalPunctuation(cleaned));
      }
    }

    if (cleanedVerses.Count == 0)
    {
      return Result.Failure<NormalizedNarrationText>(AudioErrors.InvalidNarrationInput);
    }

    var header = book.Order == 23
      ? $"Salmo {chapterNumber}."
      : $"{GetSpokenBookName(book)}, capítulo {chapterNumber}.";

    var builder = new StringBuilder();
    builder.Append(header);
    builder.Append("\n\n");
    builder.Append(string.Join(' ', cleanedVerses));

    var normalized = CollapseExtraWhitespace(builder.ToString());
    return Result.Success(new NormalizedNarrationText(normalized, normalized.Length, CurrentVersion));
  }

  /// <summary>
  /// Normaliza uma leitura da Liturgia da Palavra (<c>FirstReading</c>, <c>SecondReading</c> ou <c>Gospel</c>).
  /// </summary>
  /// <param name="section">Seção litúrgica narrada.</param>
  /// <param name="reference">Referência bíblica da leitura (ex.: <c>1Cor 13,1-13</c>).</param>
  /// <param name="title">Título editorial opcional da leitura.</param>
  /// <param name="rawText">Texto integral da leitura.</param>
  /// <returns><see cref="Result{T}"/> com o texto normalizado ou erro de validação.</returns>
  public Result<NormalizedNarrationText> NormalizeLiturgyReading(
    LiturgyAudioSectionKind section,
    string reference,
    string? title,
    string rawText)
  {
    var cleanedBody = CleanNarrationBody(rawText);
    if (string.IsNullOrWhiteSpace(cleanedBody))
    {
      return Result.Failure<NormalizedNarrationText>(AudioErrors.InvalidNarrationInput);
    }

    var announcement = section switch
    {
      LiturgyAudioSectionKind.FirstReading => "Primeira Leitura.",
      LiturgyAudioSectionKind.SecondReading => "Segunda Leitura.",
      LiturgyAudioSectionKind.Gospel => "Evangelho.",
      LiturgyAudioSectionKind.Psalm => "Salmo Responsorial.",
      _ => "Leitura."
    };

    var expandedReference = ExpandBiblicalReference(reference);
    var cleanedTitle = CleanTitle(title);

    var parts = new List<string> { announcement };
    if (!string.IsNullOrWhiteSpace(expandedReference))
    {
      parts.Add(EnsureTerminalPunctuation(expandedReference));
    }
    else if (!string.IsNullOrWhiteSpace(cleanedTitle))
    {
      parts.Add(EnsureTerminalPunctuation(cleanedTitle));
    }

    parts.Add(cleanedBody);

    var normalized = CollapseExtraWhitespace(string.Join("\n\n", parts));
    return Result.Success(new NormalizedNarrationText(normalized, normalized.Length, CurrentVersion));
  }

  /// <summary>
  /// Normaliza o Salmo Responsorial da Liturgia da Palavra com refrão inicial e pausas entre estrofes.
  /// </summary>
  /// <param name="reference">Referência do salmo (ex.: <c>Sl 22(23)</c>).</param>
  /// <param name="refrain">Refrão responsorial.</param>
  /// <param name="rawText">Texto das estrofes do salmo.</param>
  /// <returns><see cref="Result{T}"/> com o texto normalizado ou erro de validação.</returns>
  public Result<NormalizedNarrationText> NormalizeLiturgyPsalm(
    string reference,
    string refrain,
    string rawText)
  {
    var cleanedRefrain = CleanNarrationBody(refrain);
    var cleanedRaw = NormalizeLineEndings(rawText ?? string.Empty).Trim();

    if (string.IsNullOrWhiteSpace(cleanedRefrain) && string.IsNullOrWhiteSpace(cleanedRaw))
    {
      return Result.Failure<NormalizedNarrationText>(AudioErrors.InvalidNarrationInput);
    }

    var expandedReference = ExpandBiblicalReference(reference);
    var parts = new List<string> { "Salmo Responsorial." };

    if (!string.IsNullOrWhiteSpace(expandedReference))
    {
      parts.Add(EnsureTerminalPunctuation(expandedReference));
    }

    var formattedRefrain = string.IsNullOrWhiteSpace(cleanedRefrain)
      ? null
      : EnsureTerminalPunctuation(cleanedRefrain);

    if (formattedRefrain is not null)
    {
      parts.Add(formattedRefrain);
    }

    var stanzas = ParagraphSplitRegex()
      .Split(cleanedRaw)
      .Select(CleanNarrationBody)
      .Where(s => !string.IsNullOrWhiteSpace(s))
      .ToList();

    foreach (var stanza in stanzas)
    {
      parts.Add(EnsureTerminalPunctuation(stanza));
      if (formattedRefrain is not null)
      {
        parts.Add(formattedRefrain);
      }
    }

    var normalized = CollapseExtraWhitespace(string.Join("\n\n", parts));
    return Result.Success(new NormalizedNarrationText(normalized, normalized.Length, CurrentVersion));
  }

  /// <summary>
  /// Expande uma referência bíblica abreviada (ex.: <c>Gn 1,1-5</c>, <c>1Cor 13,1-13</c>, <c>Sl 22(23)</c>) para leitura falada natural.
  /// </summary>
  /// <param name="reference">Referência bíblica bruta.</param>
  /// <returns>Texto expandido ou a própria referência limpa quando não reconhecida.</returns>
  public string ExpandBiblicalReference(string? reference)
  {
    if (string.IsNullOrWhiteSpace(reference))
    {
      return string.Empty;
    }

    var trimmed = reference.Trim();
    var match = ReferencePrefixRegex().Match(trimmed);
    if (!match.Success)
    {
      return trimmed;
    }

    var bookToken = match.Groups["book"].Value.Trim();
    var remainder = match.Groups["rest"].Value.Trim();

    if (!CatholicBibleCanon.TryResolve(bookToken, out var book) || book is null)
    {
      return trimmed;
    }

    // Salmo possui formato específico (ex.: "Sl 22(23)" -> "Salmo 22").
    if (book.Order == 23)
    {
      var psalmMatch = PsalmNumberRegex().Match(remainder);
      return psalmMatch.Success
        ? $"Salmo {psalmMatch.Groups["num"].Value}"
        : "Salmo";
    }

    var spokenBook = GetSpokenBookName(book);
    if (string.IsNullOrWhiteSpace(remainder))
    {
      return spokenBook;
    }

    var chapterVerseMatch = ChapterAndVersesRegex().Match(remainder);
    if (!chapterVerseMatch.Success)
    {
      return spokenBook;
    }

    var chapter = chapterVerseMatch.Groups["chapter"].Value;
    var verseStart = chapterVerseMatch.Groups["vstart"].Value;
    var verseEnd = chapterVerseMatch.Groups["vend"].Value;

    if (string.IsNullOrWhiteSpace(verseStart))
    {
      return $"{spokenBook}, capítulo {chapter}";
    }

    if (!string.IsNullOrWhiteSpace(verseEnd))
    {
      return $"{spokenBook}, capítulo {chapter}, versículos {verseStart} a {verseEnd}";
    }

    return $"{spokenBook}, capítulo {chapter}, versículo {verseStart}";
  }

  /// <summary>
  /// Calcula o hash SHA-256 determinístico (64 caracteres hexadecimais minúsculos) para chave de cache global (ADR-0055).
  /// </summary>
  /// <param name="normalizedText">Texto normalizado.</param>
  /// <param name="voiceId">Identificador da voz TTS.</param>
  /// <param name="modelId">Identificador do modelo TTS.</param>
  /// <param name="normalizerVersion">Versão do normalizador.</param>
  /// <returns>Hash SHA-256 hexadecimal em minúsculas.</returns>
  public string ComputeContentHash(
    string normalizedText,
    string voiceId,
    string modelId,
    string normalizerVersion)
  {
    var payload = $"{normalizedText}\n{voiceId.Trim()}\n{modelId.Trim()}\n{normalizerVersion.Trim()}";
    var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
    return Convert.ToHexString(bytes).ToLowerInvariant();
  }

  private static string GetSpokenBookName(CatholicBibleBook book) =>
    SpokenBookNamesByOrder.TryGetValue(book.Order, out var spoken)
      ? spoken
      : book.CanonicalName;

  private static string CleanTitle(string? title)
  {
    if (string.IsNullOrWhiteSpace(title))
    {
      return string.Empty;
    }

    return InlineWhitespaceRegex().Replace(NormalizeLineEndings(title), " ").Trim();
  }

  private static string CleanNarrationBody(string? raw)
  {
    if (string.IsNullOrWhiteSpace(raw))
    {
      return string.Empty;
    }

    var text = NormalizeLineEndings(raw);
    text = SuperscriptDigitsRegex().Replace(text, string.Empty);

    var lines = text.Split('\n');
    for (var i = 0; i < lines.Length; i++)
    {
      var line = lines[i].Trim();
      if (line.Length == 0)
      {
        lines[i] = string.Empty;
        continue;
      }

      // Remove numeração de versículo no início de linha (ex.: "1 No princípio", "2. A terra", "12a) Disse").
      line = LeadingVerseNumberRegex().Replace(line, string.Empty);
      // Remove numeração de versículo embutida após pontuação de pausa (ex.: ", 2 se não tiver").
      line = InlineVerseNumberRegex().Replace(line, string.Empty);
      line = InlineWhitespaceRegex().Replace(line, " ").Trim();
      lines[i] = line;
    }

    return CollapseExtraWhitespace(string.Join('\n', lines));
  }

  private static string NormalizeLineEndings(string value) =>
    value.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

  private static string CollapseExtraWhitespace(string value)
  {
    var collapsedLines = MultipleBlankLinesRegex().Replace(value, "\n\n");
    return collapsedLines.Trim();
  }

  private static string EnsureTerminalPunctuation(string text)
  {
    var trimmed = text.Trim();
    if (trimmed.Length == 0)
    {
      return trimmed;
    }

    var last = trimmed[^1];
    return last is '.' or '!' or '?' or ':' or ';'
      ? trimmed
      : $"{trimmed}.";
  }

  [GeneratedRegex(@"[\u00B2\u00B3\u00B9\u2070\u2074-\u2079]+", RegexOptions.CultureInvariant)]
  private static partial Regex SuperscriptDigitsRegex();

  [GeneratedRegex(@"^\s*\d{1,3}[a-b]?[\.\)\-:]?\s+(?=\p{L})", RegexOptions.CultureInvariant)]
  private static partial Regex LeadingVerseNumberRegex();

  [GeneratedRegex(@"(?<=[.!?;:,]\s+)\d{1,3}[a-b]?\s+(?=\p{L})", RegexOptions.CultureInvariant)]
  private static partial Regex InlineVerseNumberRegex();

  [GeneratedRegex(@"[ \t]+", RegexOptions.CultureInvariant)]
  private static partial Regex InlineWhitespaceRegex();

  [GeneratedRegex(@"\n{3,}", RegexOptions.CultureInvariant)]
  private static partial Regex MultipleBlankLinesRegex();

  [GeneratedRegex(@"\n\s*\n+", RegexOptions.CultureInvariant)]
  private static partial Regex ParagraphSplitRegex();

  [GeneratedRegex(@"^(?<book>(?:[1-3]\s*)?[\p{L}\.]+)\s*(?<rest>.*)$", RegexOptions.CultureInvariant)]
  private static partial Regex ReferencePrefixRegex();

  [GeneratedRegex(@"^(?<num>\d{1,3})", RegexOptions.CultureInvariant)]
  private static partial Regex PsalmNumberRegex();

  [GeneratedRegex(@"^(?<chapter>\d{1,3})(?:\s*[,:]\s*(?<vstart>\d{1,3})[a-z]?(?:\s*[-–]\s*(?<vend>\d{1,3})[a-z]?)?)?", RegexOptions.CultureInvariant)]
  private static partial Regex ChapterAndVersesRegex();
}
