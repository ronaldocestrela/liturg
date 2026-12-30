using System.Text.RegularExpressions;
using Liturg.SharedKernel.Bible;

namespace Liturg.Modules.Assistant.Domain.Knowledge;

/// <summary>
/// Consulta exata extraída para um parágrafo ou intervalo de parágrafos do Catecismo da Igreja Católica.
/// </summary>
/// <param name="StartParagraph">Parágrafo inicial (1 a 2865).</param>
/// <param name="EndParagraph">Parágrafo final (maior ou igual ao inicial, até 2865).</param>
public sealed record CatechismReferenceQuery(int StartParagraph, int EndParagraph);

/// <summary>
/// Consulta exata extraída para uma passagem da Bíblia Católica.
/// </summary>
/// <param name="BookAbbreviation">Abreviação canônica CNBB do livro (ex.: <c>Jo</c>, <c>2Mc</c>).</param>
/// <param name="Chapter">Número do capítulo.</param>
/// <param name="VerseStart">Versículo inicial opcional.</param>
/// <param name="VerseEnd">Versículo final opcional.</param>
public sealed record BibleReferenceQuery(
  string BookAbbreviation,
  int Chapter,
  int? VerseStart,
  int? VerseEnd);

/// <summary>
/// Conjunto de referências canônicas detectadas em uma pergunta do usuário para a Camada 1 da busca híbrida (ADR-0033).
/// </summary>
/// <param name="CatechismReferences">Referências explícitas do CIC encontradas.</param>
/// <param name="BibleReferences">Referências explícitas da Bíblia Católica encontradas.</param>
public sealed record ParsedCanonicalReferences(
  IReadOnlyList<CatechismReferenceQuery> CatechismReferences,
  IReadOnlyList<BibleReferenceQuery> BibleReferences)
{
  /// <summary>
  /// Indica se ao menos uma referência explícita do CIC ou da Bíblia foi encontrada.
  /// </summary>
  public bool HasAny => CatechismReferences.Count > 0 || BibleReferences.Count > 0;
}

/// <summary>
/// Parser determinístico de referências explícitas do CIC e da Bíblia Católica em consultas em linguagem natural.
/// </summary>
public static partial class CanonicalReferenceParser
{
  [GeneratedRegex(
    @"\b(?:cic|catecismo(?:\s+da\s+igreja\s+catolica)?)\s*(?:,?\s*(?:n\.?|nn\.?|par\.?|paragrafo|§+)\s*)?(?<start>\d{1,4})(?:\s*[-–]\s*(?<end>\d{1,4}))?\b",
    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
  private static partial Regex CatechismRegex();

  private static readonly Regex BibleRegex = BuildBibleRegex();

  /// <summary>
  /// Extrai todas as referências canônicas válidas do CIC e da Bíblia Católica presentes no texto informado.
  /// </summary>
  /// <param name="queryText">Pergunta ou frase fornecida pelo usuário.</param>
  /// <returns>Referências canônicas deduplicadas prontas para lookup estruturado no repositório.</returns>
  public static ParsedCanonicalReferences Parse(string? queryText)
  {
    if (string.IsNullOrWhiteSpace(queryText))
    {
      return new ParsedCanonicalReferences([], []);
    }

    var normalizedForMatching = NormalizePreservingSeparators(queryText);

    var catechismRefs = new List<CatechismReferenceQuery>();
    var seenCatechism = new HashSet<(int, int)>();
    foreach (Match match in CatechismRegex().Matches(normalizedForMatching))
    {
      if (!int.TryParse(match.Groups["start"].Value, out var start))
      {
        continue;
      }

      var end = match.Groups["end"].Success && int.TryParse(match.Groups["end"].Value, out var parsedEnd)
        ? parsedEnd
        : start;

      if (start is < CatechismChunker.MinParagraphNumber or > CatechismChunker.MaxParagraphNumber ||
        end is < CatechismChunker.MinParagraphNumber or > CatechismChunker.MaxParagraphNumber ||
        end < start)
      {
        continue;
      }

      // Evita faixas desproporcionais em uma única citação (máximo 15 parágrafos contíguos por lookup).
      if (end - start > 15)
      {
        end = start + 15;
      }

      if (seenCatechism.Add((start, end)))
      {
        catechismRefs.Add(new CatechismReferenceQuery(start, end));
      }
    }

    var bibleRefs = new List<BibleReferenceQuery>();
    var seenBible = new HashSet<(string, int, int?, int?)>();
    foreach (Match match in BibleRegex.Matches(normalizedForMatching))
    {
      var rawBook = match.Groups["book"].Value.Trim();
      if (!CatholicBibleCanon.TryResolve(rawBook, out var book) || book is null)
      {
        continue;
      }

      if (!int.TryParse(match.Groups["chapter"].Value, out var chapter) || chapter <= 0)
      {
        continue;
      }

      int? verseStart = null;
      int? verseEnd = null;
      if (match.Groups["vstart"].Success && int.TryParse(match.Groups["vstart"].Value, out var parsedStart) && parsedStart > 0)
      {
        verseStart = parsedStart;
        verseEnd = match.Groups["vend"].Success && int.TryParse(match.Groups["vend"].Value, out var parsedEnd) && parsedEnd >= parsedStart
          ? parsedEnd
          : parsedStart;
      }

      if (seenBible.Add((book.Abbreviation, chapter, verseStart, verseEnd)))
      {
        bibleRefs.Add(new BibleReferenceQuery(book.Abbreviation, chapter, verseStart, verseEnd));
      }
    }

    return new ParsedCanonicalReferences(catechismRefs, bibleRefs);
  }

  private static Regex BuildBibleRegex()
  {
    var bookAlternation = string.Join(
      "|",
      CatholicBibleCanon.OrderedNormalizedTokens.Select(Regex.Escape));

    var pattern =
      $@"(?<![\p{{L}}\p{{N}}])(?<book>{bookAlternation})\.?\s+(?<chapter>\d{{1,3}})(?:\s*[,:]\s*(?<vstart>\d{{1,3}})(?:\s*[-–]\s*(?<vend>\d{{1,3}}))?)?(?!\d)";

    return new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
  }

  private static string NormalizePreservingSeparators(string input)
  {
    var decomposed = input.Normalize(System.Text.NormalizationForm.FormD);
    var sb = new System.Text.StringBuilder(decomposed.Length);
    foreach (var ch in decomposed)
    {
      if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) == System.Globalization.UnicodeCategory.NonSpacingMark)
      {
        continue;
      }

      sb.Append(ch);
    }

    return sb.ToString();
  }
}
