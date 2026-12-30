using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel;
using Liturg.SharedKernel.Bible;

namespace Liturg.Modules.Bible.Application.Ingestion;

/// <summary>
/// Requisição de execução do caso de uso de ingestão idempotente do texto bíblico no schema <c>bible</c>.
/// </summary>
/// <param name="Document">Documento estruturado da Bíblia Católica a ser validado e ingerido.</param>
/// <param name="DryRun">Quando <c>true</c>, valida e calcula o relatório de alterações sem gravar no banco.</param>
public sealed record IngestBibleCorpusRequest(
  BibleCorpusDocument Document,
  bool DryRun = false);

/// <summary>
/// Relatório consolidado da execução de <see cref="IngestBibleCorpusCommand"/>.
/// </summary>
/// <param name="DryRun">Indica se a execução foi apenas uma simulação sem escrita no banco.</param>
/// <param name="CorpusVersion">Versão do corpus processado.</param>
/// <param name="TranslationName">Nome oficial da tradução processada.</param>
/// <param name="TotalBooks">Total de livros canônicos validados (73).</param>
/// <param name="TotalChapters">Total de capítulos canônicos validados (1.301).</param>
/// <param name="TotalVerses">Total de versículos validados (34.746).</param>
/// <param name="InsertedChapters">Quantidade de capítulos novos inseridos (ou elegíveis em dry-run).</param>
/// <param name="UpdatedChapters">Quantidade de capítulos modificados atualizados (ou elegíveis em dry-run).</param>
/// <param name="SkippedUnchangedChapters">Quantidade de capítulos pulados por possuírem o mesmo <c>ContentHash</c>.</param>
public sealed record BibleIngestionReport(
  bool DryRun,
  string CorpusVersion,
  string TranslationName,
  int TotalBooks,
  int TotalChapters,
  int TotalVerses,
  int InsertedChapters,
  int UpdatedChapters,
  int SkippedUnchangedChapters);

/// <summary>
/// Caso de uso responsável por validar estruturalmente, reordenar canonicamente via <see cref="CatholicBibleCanon"/>
/// e persistir de forma idempotente (por <c>ContentHash</c>) o corpus integral da Bíblia Católica.
/// </summary>
/// <param name="ingestionRepository">Repositório de escrita e consulta de hashes do módulo <c>Bible</c>.</param>
public sealed class IngestBibleCorpusCommand(IBibleIngestionRepository ingestionRepository)
{
  /// <summary>
  /// Valida, normaliza em ordem canônica (1..73 e 1..1301) e executa a ingestão idempotente do corpus bíblico.
  /// </summary>
  /// <param name="request">Documento do corpus e parâmetros da execução.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com o relatório de ingestão ou falha previsível de validação/persistência.</returns>
  public async Task<Result<BibleIngestionReport>> ExecuteAsync(
    IngestBibleCorpusRequest request,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(request);

    var preparedResult = PrepareCanonicalCorpus(request.Document);
    if (preparedResult.IsFailure)
    {
      return Result.Failure<BibleIngestionReport>(preparedResult.Error);
    }

    var prepared = preparedResult.Value;
    var existingHashes = await ingestionRepository.GetExistingChapterHashesAsync(cancellationToken);

    var chaptersToUpsert = new List<BibleChapter>();
    var insertedCount = 0;
    var updatedCount = 0;
    var skippedCount = 0;

    foreach (var chapter in prepared.Chapters)
    {
      if (!existingHashes.TryGetValue(chapter.CanonicalIndex, out var existingHash))
      {
        insertedCount++;
        chaptersToUpsert.Add(chapter);
      }
      else if (!string.Equals(existingHash, chapter.ContentHash, StringComparison.Ordinal))
      {
        updatedCount++;
        chaptersToUpsert.Add(chapter);
      }
      else
      {
        skippedCount++;
      }
    }

    if (!request.DryRun)
    {
      var upsertBooksResult = await ingestionRepository.UpsertBooksAsync(prepared.Books, cancellationToken);
      if (upsertBooksResult.IsFailure)
      {
        return Result.Failure<BibleIngestionReport>(upsertBooksResult.Error);
      }

      if (chaptersToUpsert.Count > 0)
      {
        var upsertChaptersResult = await ingestionRepository.UpsertChaptersAsync(chaptersToUpsert, cancellationToken);
        if (upsertChaptersResult.IsFailure)
        {
          return Result.Failure<BibleIngestionReport>(upsertChaptersResult.Error);
        }
      }
    }

    return Result.Success(
      new BibleIngestionReport(
        DryRun: request.DryRun,
        CorpusVersion: prepared.CorpusVersion,
        TranslationName: prepared.TranslationName,
        TotalBooks: prepared.Books.Count,
        TotalChapters: prepared.Chapters.Count,
        TotalVerses: prepared.TotalVerses,
        InsertedChapters: insertedCount,
        UpdatedChapters: updatedCount,
        SkippedUnchangedChapters: skippedCount));
  }

  private static Result<PreparedBibleCorpus> PrepareCanonicalCorpus(BibleCorpusDocument? document)
  {
    if (document is null || document.Books is null || document.Books.Count == 0)
    {
      return Result.Failure<PreparedBibleCorpus>(BibleErrors.EmptyCorpus);
    }

    if (string.IsNullOrWhiteSpace(document.CorpusVersion))
    {
      return Result.Failure<PreparedBibleCorpus>(BibleErrors.InvalidCorpusVersion);
    }

    if (string.IsNullOrWhiteSpace(document.TranslationName))
    {
      return Result.Failure<PreparedBibleCorpus>(BibleErrors.InvalidTranslationName);
    }

    var corpusVersion = document.CorpusVersion.Trim();
    var translationName = document.TranslationName.Trim();

    var resolvedBooks = new SortedDictionary<int, (CatholicBibleBook Canonical, BibleBookDocument Source)>();
    foreach (var bookDoc in document.Books)
    {
      if (bookDoc is null || !CatholicBibleCanon.TryResolve(bookDoc.Abbreviation, out var canonical) || canonical is null)
      {
        return Result.Failure<PreparedBibleCorpus>(BibleErrors.UnknownBook);
      }

      if (!resolvedBooks.TryAdd(canonical.Order, (canonical, bookDoc)))
      {
        return Result.Failure<PreparedBibleCorpus>(BibleErrors.DuplicateBook);
      }
    }

    if (resolvedBooks.Count != BibleModule.ExpectedBookCount)
    {
      return Result.Failure<PreparedBibleCorpus>(BibleErrors.IncompleteCanon);
    }

    var canonicalBooks = new List<BibleBook>(BibleModule.ExpectedBookCount);
    var canonicalChapters = new List<BibleChapter>(BibleModule.ExpectedChapterCount);
    var canonicalIndex = 1;
    var totalVerses = 0;

    foreach (var (order, (canonical, sourceBook)) in resolvedBooks)
    {
      if (sourceBook.Chapters is null || sourceBook.Chapters.Count == 0)
      {
        return Result.Failure<PreparedBibleCorpus>(BibleErrors.InvalidBookStructure);
      }

      // Garante unicidade e ordenação crescente dos capítulos dentro do livro antes de atribuir CanonicalIndex.
      // Nota: preserva números originais positivos e únicos do corpus-fonte (edição D), sem rejeitar omissões
      // crítico-textuais de numeração presentes em biblia-catolica.json.
      var orderedChapters = new SortedDictionary<int, BibleChapterDocument>();
      foreach (var chapterDoc in sourceBook.Chapters)
      {
        if (chapterDoc is null || chapterDoc.Number <= 0 || chapterDoc.Verses is null || chapterDoc.Verses.Count == 0)
        {
          return Result.Failure<PreparedBibleCorpus>(BibleErrors.InvalidChapterStructure);
        }

        if (!orderedChapters.TryAdd(chapterDoc.Number, chapterDoc))
        {
          return Result.Failure<PreparedBibleCorpus>(BibleErrors.InvalidChapterStructure);
        }
      }

      var bookVerseCount = 0;
      foreach (var (chapterNumber, chapterDoc) in orderedChapters)
      {
        var verses = new BibleVerse[chapterDoc.Verses.Count];
        for (var i = 0; i < chapterDoc.Verses.Count; i++)
        {
          var v = chapterDoc.Verses[i];
          if (v is null)
          {
            return Result.Failure<PreparedBibleCorpus>(BibleErrors.InvalidVerseStructure);
          }

          verses[i] = new BibleVerse(v.Number, v.Text);
        }

        var chapterResult = BibleChapter.Create(
          canonicalIndex++,
          order,
          canonical.Abbreviation,
          canonical.CanonicalName,
          chapterNumber,
          corpusVersion,
          translationName,
          verses);

        if (chapterResult.IsFailure)
        {
          return Result.Failure<PreparedBibleCorpus>(chapterResult.Error);
        }

        canonicalChapters.Add(chapterResult.Value);
        bookVerseCount += chapterResult.Value.VerseCount;
      }

      var bookResult = BibleBook.Create(
        order,
        canonical.Abbreviation,
        canonical.CanonicalName,
        canonical.Testament,
        canonical.IsDeuterocanonical,
        orderedChapters.Count,
        bookVerseCount);

      if (bookResult.IsFailure)
      {
        return Result.Failure<PreparedBibleCorpus>(bookResult.Error);
      }

      canonicalBooks.Add(bookResult.Value);
      totalVerses += bookVerseCount;
    }

    if (canonicalChapters.Count != BibleModule.ExpectedChapterCount)
    {
      return Result.Failure<PreparedBibleCorpus>(BibleErrors.UnexpectedChapterCount);
    }

    if (totalVerses != BibleModule.ExpectedVerseCount)
    {
      return Result.Failure<PreparedBibleCorpus>(BibleErrors.UnexpectedVerseCount);
    }

    return Result.Success(
      new PreparedBibleCorpus(
        corpusVersion,
        translationName,
        canonicalBooks,
        canonicalChapters,
        totalVerses));
  }

  private sealed record PreparedBibleCorpus(
    string CorpusVersion,
    string TranslationName,
    IReadOnlyList<BibleBook> Books,
    IReadOnlyList<BibleChapter> Chapters,
    int TotalVerses);
}
