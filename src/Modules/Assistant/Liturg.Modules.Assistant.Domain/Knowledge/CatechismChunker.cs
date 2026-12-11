using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Domain.Knowledge;

/// <summary>
/// Entrada estruturada de um parágrafo numerado do Catecismo da Igreja Católica.
/// </summary>
/// <param name="ParagraphNumber">Número oficial do parágrafo (1 a 2865).</param>
/// <param name="PartTitle">Título da Parte do Catecismo.</param>
/// <param name="SectionTitle">Título da Seção do Catecismo.</param>
/// <param name="ChapterTitle">Título do Capítulo do Catecismo.</param>
/// <param name="ArticleTitle">Título do Artigo do Catecismo.</param>
/// <param name="Text">Texto integral do parágrafo.</param>
public sealed record CatechismParagraphInput(
  int ParagraphNumber,
  string? PartTitle,
  string? SectionTitle,
  string? ChapterTitle,
  string? ArticleTitle,
  string Text);

/// <summary>
/// Serviço de domínio responsável por transformar parágrafos do Catecismo da Igreja Católica em chunks estruturados.
/// </summary>
public static class CatechismChunker
{
  /// <summary>
  /// Primeiro parágrafo oficial do Catecismo da Igreja Católica.
  /// </summary>
  public const int MinParagraphNumber = 1;

  /// <summary>
  /// Último parágrafo oficial do Catecismo da Igreja Católica.
  /// </summary>
  public const int MaxParagraphNumber = 2865;

  /// <summary>
  /// Converte parágrafos do CIC em rascunhos de chunk individuais (1 chunk por parágrafo numerado, conforme ADR-0033).
  /// </summary>
  /// <param name="corpusVersion">Identificador da versão do corpus do Catecismo.</param>
  /// <param name="paragraphs">Coleção de parágrafos numerados a processar.</param>
  /// <returns><see cref="Result{T}"/> com a lista ordenada de rascunhos ou erro de validação.</returns>
  public static Result<IReadOnlyList<KnowledgeChunkDraft>> Chunk(
    string corpusVersion,
    IEnumerable<CatechismParagraphInput> paragraphs)
  {
    ArgumentNullException.ThrowIfNull(paragraphs);

    if (string.IsNullOrWhiteSpace(corpusVersion))
    {
      return Result.Failure<IReadOnlyList<KnowledgeChunkDraft>>(KnowledgeErrors.InvalidCorpusVersion);
    }

    var trimmedVersion = corpusVersion.Trim();
    var seenNumbers = new HashSet<int>();
    var drafts = new List<KnowledgeChunkDraft>();

    foreach (var paragraph in paragraphs)
    {
      if (paragraph.ParagraphNumber is < MinParagraphNumber or > MaxParagraphNumber)
      {
        return Result.Failure<IReadOnlyList<KnowledgeChunkDraft>>(KnowledgeErrors.InvalidCatechismParagraphNumber);
      }

      if (!seenNumbers.Add(paragraph.ParagraphNumber))
      {
        return Result.Failure<IReadOnlyList<KnowledgeChunkDraft>>(KnowledgeErrors.DuplicateCatechismParagraph);
      }

      var normalized = KnowledgeChunk.NormalizeWhitespace(paragraph.Text);
      if (string.IsNullOrEmpty(normalized))
      {
        return Result.Failure<IReadOnlyList<KnowledgeChunkDraft>>(KnowledgeErrors.EmptyContent);
      }

      var part = NormalizeOptional(paragraph.PartTitle);
      var section = NormalizeOptional(paragraph.SectionTitle);
      var chapter = NormalizeOptional(paragraph.ChapterTitle);
      var article = NormalizeOptional(paragraph.ArticleTitle);

      var canonicalReference = $"CIC, n. {paragraph.ParagraphNumber}";
      var chunkKey = $"cic:{paragraph.ParagraphNumber}";
      var hierarchyContext = $"{part}|{section}|{chapter}|{article}";
      var hash = KnowledgeChunk.ComputeContentHash(
        KnowledgeSourceType.Catechism,
        trimmedVersion,
        canonicalReference,
        normalized,
        hierarchyContext);

      drafts.Add(
        new KnowledgeChunkDraft(
          KnowledgeSourceType.Catechism,
          chunkKey,
          trimmedVersion,
          canonicalReference,
          paragraph.Text.Trim(),
          normalized,
          hash,
          paragraph.ParagraphNumber,
          part,
          section,
          chapter,
          article,
          Testament: null,
          BookName: null,
          BookAbbreviation: null,
          BookOrder: null,
          Chapter: null,
          VerseStart: null,
          VerseEnd: null));
    }

    drafts.Sort((a, b) => Nullable.Compare(a.ParagraphNumber, b.ParagraphNumber));
    return Result.Success<IReadOnlyList<KnowledgeChunkDraft>>(drafts);
  }

  private static string? NormalizeOptional(string? value) =>
    string.IsNullOrWhiteSpace(value) ? null : KnowledgeChunk.NormalizeWhitespace(value);
}
