using Liturg.SharedKernel;
using Liturg.SharedKernel.Bible;

namespace Liturg.Modules.Assistant.Domain.Knowledge;

/// <summary>
/// Parâmetros validados de janelamento de versículos da Bíblia Católica conforme ADR-0033.
/// </summary>
public sealed record BibleChunkingOptions
{
  /// <summary>
  /// Limite mínimo de versículos por janela definido na ADR-0033.
  /// </summary>
  public const int MinWindowSize = 4;

  /// <summary>
  /// Limite máximo de versículos por janela definido na ADR-0033.
  /// </summary>
  public const int MaxWindowSize = 8;

  /// <summary>
  /// Sobreposição mínima de versículos definida na ADR-0033.
  /// </summary>
  public const int MinOverlap = 1;

  /// <summary>
  /// Sobreposição máxima de versículos definida na ADR-0033.
  /// </summary>
  public const int MaxOverlap = 2;

  private BibleChunkingOptions(int windowSize, int overlap)
  {
    WindowSize = windowSize;
    Overlap = overlap;
  }

  /// <summary>
  /// Configuração padrão recomendada (janela de 6 versículos com overlap de 2 versículos).
  /// </summary>
  public static BibleChunkingOptions Default { get; } = new(6, 2);

  /// <summary>
  /// Quantidade máxima de versículos contíguos por chunk dentro do mesmo capítulo.
  /// </summary>
  public int WindowSize { get; }

  /// <summary>
  /// Quantidade de versículos sobrepostos entre janelas consecutivas do mesmo capítulo.
  /// </summary>
  public int Overlap { get; }

  /// <summary>
  /// Cria opções de janelamento validadas conforme os limites da ADR-0033.
  /// </summary>
  /// <param name="windowSize">Tamanho da janela (4 a 8 versículos).</param>
  /// <param name="overlap">Sobreposição entre janelas (1 a 2 versículos).</param>
  /// <returns><see cref="Result{T}"/> com as opções válidas ou erro de validação.</returns>
  public static Result<BibleChunkingOptions> Create(int windowSize, int overlap)
  {
    if (windowSize is < MinWindowSize or > MaxWindowSize ||
      overlap is < MinOverlap or > MaxOverlap ||
      overlap >= windowSize)
    {
      return Result.Failure<BibleChunkingOptions>(KnowledgeErrors.InvalidBibleChunkingOptions);
    }

    return Result.Success(new BibleChunkingOptions(windowSize, overlap));
  }
}

/// <summary>
/// Entrada estruturada de um versículo bíblico.
/// </summary>
/// <param name="Number">Número do versículo (positivo).</param>
/// <param name="Text">Texto integral do versículo.</param>
public sealed record BibleVerseInput(int Number, string Text);

/// <summary>
/// Entrada estruturada de um capítulo bíblico.
/// </summary>
/// <param name="Number">Número do capítulo (positivo).</param>
/// <param name="Verses">Versículos pertencentes ao capítulo.</param>
public sealed record BibleChapterInput(int Number, IReadOnlyList<BibleVerseInput> Verses);

/// <summary>
/// Entrada estruturada de um livro da Bíblia Católica.
/// </summary>
/// <param name="BookIdentifier">Abreviação CNBB ou nome do livro (ex.: <c>Jo</c>, <c>2Mc</c>, <c>Mateus</c>).</param>
/// <param name="Chapters">Capítulos do livro.</param>
public sealed record BibleBookInput(string BookIdentifier, IReadOnlyList<BibleChapterInput> Chapters);

/// <summary>
/// Serviço de domínio responsável por gerar chunks em janelas contíguas de versículos da Bíblia Católica.
/// </summary>
public static class BibleChunker
{
  /// <summary>
  /// Converte livros, capítulos e versículos bíblicos em chunks estruturados sem jamais quebrar versículos ao meio
  /// nem cruzar fronteiras de capítulo.
  /// </summary>
  /// <param name="corpusVersion">Identificador da versão do corpus bíblico.</param>
  /// <param name="books">Coleção de livros da Bíblia Católica.</param>
  /// <param name="options">Parâmetros de janela e sobreposição de versículos.</param>
  /// <returns><see cref="Result{T}"/> com os rascunhos de chunks gerados ou erro de validação.</returns>
  public static Result<IReadOnlyList<KnowledgeChunkDraft>> Chunk(
    string corpusVersion,
    IEnumerable<BibleBookInput> books,
    BibleChunkingOptions options)
  {
    ArgumentNullException.ThrowIfNull(books);
    ArgumentNullException.ThrowIfNull(options);

    if (string.IsNullOrWhiteSpace(corpusVersion))
    {
      return Result.Failure<IReadOnlyList<KnowledgeChunkDraft>>(KnowledgeErrors.InvalidCorpusVersion);
    }

    var trimmedVersion = corpusVersion.Trim();
    var seenBooks = new HashSet<int>();
    var drafts = new List<KnowledgeChunkDraft>();
    var step = options.WindowSize - options.Overlap;

    foreach (var bookInput in books)
    {
      if (!CatholicBibleCanon.TryResolve(bookInput.BookIdentifier, out var canonicalBook) || canonicalBook is null)
      {
        return Result.Failure<IReadOnlyList<KnowledgeChunkDraft>>(KnowledgeErrors.UnknownBibleBook);
      }

      if (!seenBooks.Add(canonicalBook.Order))
      {
        return Result.Failure<IReadOnlyList<KnowledgeChunkDraft>>(KnowledgeErrors.InvalidBibleStructure);
      }

      var seenChapters = new HashSet<int>();
      foreach (var chapterInput in bookInput.Chapters)
      {
        if (chapterInput.Number <= 0 || !seenChapters.Add(chapterInput.Number) || chapterInput.Verses.Count == 0)
        {
          return Result.Failure<IReadOnlyList<KnowledgeChunkDraft>>(KnowledgeErrors.InvalidBibleStructure);
        }

        var orderedVerses = new List<BibleVerseInput>(chapterInput.Verses.Count);
        var seenVerses = new HashSet<int>();
        foreach (var verse in chapterInput.Verses)
        {
          if (verse.Number <= 0 || !seenVerses.Add(verse.Number))
          {
            return Result.Failure<IReadOnlyList<KnowledgeChunkDraft>>(KnowledgeErrors.InvalidBibleStructure);
          }

          if (string.IsNullOrWhiteSpace(verse.Text))
          {
            return Result.Failure<IReadOnlyList<KnowledgeChunkDraft>>(KnowledgeErrors.EmptyContent);
          }

          orderedVerses.Add(verse);
        }

        orderedVerses.Sort((a, b) => a.Number.CompareTo(b.Number));

        // Gera janelas contíguas exclusivamente dentro do mesmo capítulo, sem dividir versículos.
        var startIndex = 0;
        while (startIndex < orderedVerses.Count)
        {
          var count = Math.Min(options.WindowSize, orderedVerses.Count - startIndex);
          var slice = orderedVerses.GetRange(startIndex, count);

          var verseStart = slice[0].Number;
          var verseEnd = slice[^1].Number;
          var canonicalReference = FormatReference(canonicalBook.Abbreviation, chapterInput.Number, verseStart, verseEnd);
          var chunkKey = $"biblia:{canonicalBook.Abbreviation}:{chapterInput.Number}:{verseStart}-{verseEnd}";

          var content = string.Join(" ", slice.Select(v => $"{v.Number} {v.Text.Trim()}"));
          var normalized = KnowledgeChunk.NormalizeWhitespace(content);
          var hash = KnowledgeChunk.ComputeContentHash(
            KnowledgeSourceType.Bible,
            trimmedVersion,
            canonicalReference,
            normalized);

          drafts.Add(
            new KnowledgeChunkDraft(
              KnowledgeSourceType.Bible,
              chunkKey,
              trimmedVersion,
              canonicalReference,
              content,
              normalized,
              hash,
              ParagraphNumber: null,
              PartTitle: null,
              SectionTitle: null,
              ChapterTitle: null,
              ArticleTitle: null,
              canonicalBook.Testament,
              canonicalBook.CanonicalName,
              canonicalBook.Abbreviation,
              canonicalBook.Order,
              chapterInput.Number,
              verseStart,
              verseEnd));

          if (startIndex + count >= orderedVerses.Count)
          {
            break;
          }

          startIndex += step;
        }
      }
    }

    return Result.Success<IReadOnlyList<KnowledgeChunkDraft>>(drafts);
  }

  /// <summary>
  /// Formata a referência bíblica no padrão CNBB (<c>Jo 6,51-58</c> ou <c>Jo 3,16</c>).
  /// </summary>
  /// <param name="bookAbbreviation">Abreviação canônica do livro.</param>
  /// <param name="chapter">Número do capítulo.</param>
  /// <param name="verseStart">Versículo inicial.</param>
  /// <param name="verseEnd">Versículo final.</param>
  /// <returns>Referência bíblica formatada.</returns>
  public static string FormatReference(string bookAbbreviation, int chapter, int verseStart, int verseEnd) =>
    verseStart == verseEnd
      ? $"{bookAbbreviation} {chapter},{verseStart}"
      : $"{bookAbbreviation} {chapter},{verseStart}-{verseEnd}";
}
