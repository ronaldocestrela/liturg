using System.Security.Cryptography;
using System.Text;
using Liturg.SharedKernel;

namespace Liturg.Modules.Bible.Domain;

/// <summary>
/// Representação de domínio imutável de um capítulo canônico da Bíblia Católica e seus versículos.
/// </summary>
public sealed class BibleChapter
{
  /// <summary>
  /// Inicializa uma instância de <see cref="BibleChapter"/> a partir de dados já validados ou reidratados da persistência.
  /// </summary>
  /// <param name="canonicalIndex">Índice sequencial canônico global do capítulo (1 a 1.301).</param>
  /// <param name="bookOrder">Ordem canônica do livro (1 a 73).</param>
  /// <param name="bookAbbreviation">Abreviação canônica CNBB do livro.</param>
  /// <param name="bookName">Nome canônico em Português do Brasil do livro.</param>
  /// <param name="chapterNumber">Número do capítulo dentro do livro.</param>
  /// <param name="verseCount">Quantidade total de versículos no capítulo.</param>
  /// <param name="corpusVersion">Identificador de versão do corpus ingerido.</param>
  /// <param name="translationName">Nome oficial da tradução/edição bíblica.</param>
  /// <param name="contentHash">Hash SHA-256 determinístico do conteúdo do capítulo em hexadecimal minúsculo.</param>
  /// <param name="verses">Coleção imutável e ordenada dos versículos do capítulo.</param>
  public BibleChapter(
    int canonicalIndex,
    int bookOrder,
    string bookAbbreviation,
    string bookName,
    int chapterNumber,
    int verseCount,
    string corpusVersion,
    string translationName,
    string contentHash,
    IReadOnlyList<BibleVerse> verses)
  {
    CanonicalIndex = canonicalIndex;
    BookOrder = bookOrder;
    BookAbbreviation = bookAbbreviation;
    BookName = bookName;
    ChapterNumber = chapterNumber;
    VerseCount = verseCount;
    CorpusVersion = corpusVersion;
    TranslationName = translationName;
    ContentHash = contentHash;
    Verses = Array.AsReadOnly(verses.ToArray());
  }

  /// <summary>
  /// Índice sequencial canônico global do capítulo (1 a 1.301).
  /// </summary>
  public int CanonicalIndex { get; }

  /// <summary>
  /// Ordem canônica do livro ao qual o capítulo pertence (1 a 73).
  /// </summary>
  public int BookOrder { get; }

  /// <summary>
  /// Abreviação canônica CNBB do livro (ex.: <c>Gn</c>, <c>Sl</c>, <c>Jo</c>).
  /// </summary>
  public string BookAbbreviation { get; }

  /// <summary>
  /// Nome oficial em Português do Brasil do livro.
  /// </summary>
  public string BookName { get; }

  /// <summary>
  /// Número do capítulo dentro do livro.
  /// </summary>
  public int ChapterNumber { get; }

  /// <summary>
  /// Quantidade total de versículos do capítulo.
  /// </summary>
  public int VerseCount { get; }

  /// <summary>
  /// Identificador da versão do corpus ingerido (ex.: <c>biblia-salve-rainha-v1</c>).
  /// </summary>
  public string CorpusVersion { get; }

  /// <summary>
  /// Nome oficial da tradução bíblica (ex.: <c>Bíblia Sagrada Católica (Edição D)</c>).
  /// </summary>
  public string TranslationName { get; }

  /// <summary>
  /// Hash SHA-256 determinístico em hexadecimal minúsculo usado para upsert idempotente.
  /// </summary>
  public string ContentHash { get; }

  /// <summary>
  /// Coleção imutável dos versículos do capítulo em ordem crescente de numeração.
  /// </summary>
  public IReadOnlyList<BibleVerse> Verses { get; }

  /// <summary>
  /// Cria e valida um <see cref="BibleChapter"/>, normalizando os versículos e calculando o <see cref="ContentHash"/> determinístico.
  /// </summary>
  /// <param name="canonicalIndex">Índice sequencial canônico global (positivo).</param>
  /// <param name="bookOrder">Ordem canônica do livro (1 a 73).</param>
  /// <param name="bookAbbreviation">Abreviação canônica do livro.</param>
  /// <param name="bookName">Nome canônico do livro.</param>
  /// <param name="chapterNumber">Número do capítulo dentro do livro (positivo).</param>
  /// <param name="corpusVersion">Identificador de versão do corpus.</param>
  /// <param name="translationName">Nome oficial da tradução.</param>
  /// <param name="verses">Versículos pertencentes ao capítulo.</param>
  /// <returns><see cref="Result{T}"/> com o capítulo validado ou erro de validação.</returns>
  public static Result<BibleChapter> Create(
    int canonicalIndex,
    int bookOrder,
    string bookAbbreviation,
    string bookName,
    int chapterNumber,
    string corpusVersion,
    string translationName,
    IReadOnlyList<BibleVerse>? verses)
  {
    if (canonicalIndex <= 0 ||
      bookOrder is < 1 or > BibleModule.ExpectedBookCount ||
      string.IsNullOrWhiteSpace(bookAbbreviation) ||
      string.IsNullOrWhiteSpace(bookName) ||
      chapterNumber <= 0)
    {
      return Result.Failure<BibleChapter>(BibleErrors.InvalidChapterStructure);
    }

    if (string.IsNullOrWhiteSpace(corpusVersion))
    {
      return Result.Failure<BibleChapter>(BibleErrors.InvalidCorpusVersion);
    }

    if (string.IsNullOrWhiteSpace(translationName))
    {
      return Result.Failure<BibleChapter>(BibleErrors.InvalidTranslationName);
    }

    if (verses is null || verses.Count == 0)
    {
      return Result.Failure<BibleChapter>(BibleErrors.InvalidChapterStructure);
    }

    var seenVerses = new HashSet<int>(verses.Count);
    var normalizedVerses = new List<BibleVerse>(verses.Count);
    foreach (var verse in verses)
    {
      if (verse is null || verse.Number <= 0 || !seenVerses.Add(verse.Number) || string.IsNullOrWhiteSpace(verse.Text))
      {
        return Result.Failure<BibleChapter>(BibleErrors.InvalidVerseStructure);
      }

      normalizedVerses.Add(new BibleVerse(verse.Number, verse.Text.Trim()));
    }

    normalizedVerses.Sort(static (a, b) => a.Number.CompareTo(b.Number));

    var trimmedVersion = corpusVersion.Trim();
    var trimmedTranslation = translationName.Trim();
    var trimmedAbbr = bookAbbreviation.Trim();
    var trimmedName = bookName.Trim();

    var hash = ComputeContentHash(
      trimmedVersion,
      trimmedTranslation,
      canonicalIndex,
      bookOrder,
      chapterNumber,
      normalizedVerses);

    return Result.Success(
      new BibleChapter(
        canonicalIndex,
        bookOrder,
        trimmedAbbr,
        trimmedName,
        chapterNumber,
        normalizedVerses.Count,
        trimmedVersion,
        trimmedTranslation,
        hash,
        normalizedVerses));
  }

  /// <summary>
  /// Calcula o hash SHA-256 determinístico de um capítulo bíblico para controle de idempotência na ingestão.
  /// </summary>
  /// <param name="corpusVersion">Versão do corpus.</param>
  /// <param name="translationName">Nome da tradução.</param>
  /// <param name="canonicalIndex">Índice canônico global do capítulo.</param>
  /// <param name="bookOrder">Ordem canônica do livro.</param>
  /// <param name="chapterNumber">Número do capítulo.</param>
  /// <param name="verses">Versículos já ordenados do capítulo.</param>
  /// <returns>Hash SHA-256 em hexadecimal minúsculo (64 caracteres).</returns>
  public static string ComputeContentHash(
    string corpusVersion,
    string translationName,
    int canonicalIndex,
    int bookOrder,
    int chapterNumber,
    IReadOnlyList<BibleVerse> verses)
  {
    var sb = new StringBuilder(verses.Count * 96 + 128);
    sb.Append(corpusVersion).Append('|')
      .Append(translationName).Append('|')
      .Append(canonicalIndex).Append('|')
      .Append(bookOrder).Append('|')
      .Append(chapterNumber);

    foreach (var verse in verses)
    {
      sb.Append('\n').Append(verse.Number).Append(':').Append(verse.Text);
    }

    var bytes = Encoding.UTF8.GetBytes(sb.ToString());
    var digest = SHA256.HashData(bytes);
    return Convert.ToHexStringLower(digest);
  }
}
