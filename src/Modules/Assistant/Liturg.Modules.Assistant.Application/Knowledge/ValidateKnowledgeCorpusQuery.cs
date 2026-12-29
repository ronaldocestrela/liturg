using Liturg.Modules.Assistant.Domain.Knowledge;
using Liturg.SharedKernel;
using Liturg.SharedKernel.Bible;

namespace Liturg.Modules.Assistant.Application.Knowledge;

/// <summary>
/// Relatório estruturado resultante da validação offline dos arquivos-fonte da Bíblia Católica e do CIC.
/// </summary>
/// <param name="CatechismParagraphCount">Quantidade de parágrafos válidos do Catecismo.</param>
/// <param name="CatechismChunkCount">Quantidade de chunks do Catecismo que serão gerados.</param>
/// <param name="MissingCatechismParagraphs">Números de parágrafos ausentes no intervalo oficial 1..2865.</param>
/// <param name="BibleBookCount">Quantidade de livros canônicos válidos encontrados.</param>
/// <param name="BibleChunkCount">Quantidade de chunks bíblicos que serão gerados.</param>
/// <param name="MissingBibleBooks">Abreviações dos livros do cânon de 73 livros ausentes no arquivo.</param>
public sealed record CorpusValidationReport(
  int CatechismParagraphCount,
  int CatechismChunkCount,
  IReadOnlyList<int> MissingCatechismParagraphs,
  int BibleBookCount,
  int BibleChunkCount,
  IReadOnlyList<string> MissingBibleBooks)
{
  /// <summary>
  /// Indica se tanto os 73 livros da Bíblia quanto os 2.865 parágrafos do CIC estão completos sem lacunas.
  /// </summary>
  public bool IsCompleteOfficialCorpus =>
    MissingCatechismParagraphs.Count == 0 &&
    MissingBibleBooks.Count == 0 &&
    CatechismParagraphCount == CatechismChunker.MaxParagraphNumber &&
    BibleBookCount == CatholicBibleCanon.Books.Count;
}

/// <summary>
/// Caso de uso de validação offline da integridade estrutural e canônica dos documentos da Bíblia e do CIC.
/// </summary>
public sealed class ValidateKnowledgeCorpusQuery
{
  /// <summary>
  /// Valida os documentos fornecidos sem acessar o banco de dados nem provedores de IA.
  /// </summary>
  /// <param name="catechism">Documento opcional do Catecismo da Igreja Católica.</param>
  /// <param name="bible">Documento opcional da Bíblia Católica Apostólica Romana.</param>
  /// <param name="bibleChunkingOptions">Opções de janelamento de versículos (padrão 6 com overlap 2).</param>
  /// <returns><see cref="Result{T}"/> contendo o relatório de integridade ou erro de validação.</returns>
  public Result<CorpusValidationReport> Execute(
    CatechismCorpusDocument? catechism,
    BibleCorpusDocument? bible,
    BibleChunkingOptions? bibleChunkingOptions = null)
  {
    if (catechism is null && bible is null)
    {
      return Result.Failure<CorpusValidationReport>(KnowledgeErrors.EmptyContent);
    }

    var options = bibleChunkingOptions ?? BibleChunkingOptions.Default;

    var catechismParagraphCount = 0;
    var catechismChunkCount = 0;
    IReadOnlyList<int> missingParagraphs = [];

    if (catechism is not null)
    {
      var cicResult = CatechismChunker.Chunk(catechism.CorpusVersion, catechism.ToDomainInputs());
      if (cicResult.IsFailure)
      {
        return Result.Failure<CorpusValidationReport>(cicResult.Error);
      }

      catechismParagraphCount = catechism.Paragraphs.Count;
      catechismChunkCount = cicResult.Value.Count;

      var present = catechism.Paragraphs.Select(p => p.ParagraphNumber).ToHashSet();
      missingParagraphs = Enumerable
        .Range(CatechismChunker.MinParagraphNumber, CatechismChunker.MaxParagraphNumber)
        .Where(n => !present.Contains(n))
        .ToArray();
    }

    var bibleBookCount = 0;
    var bibleChunkCount = 0;
    IReadOnlyList<string> missingBooks = [];

    if (bible is not null)
    {
      var bibleResult = BibleChunker.Chunk(bible.CorpusVersion, bible.ToDomainInputs(), options);
      if (bibleResult.IsFailure)
      {
        return Result.Failure<CorpusValidationReport>(bibleResult.Error);
      }

      bibleBookCount = bible.Books.Count;
      bibleChunkCount = bibleResult.Value.Count;

      var presentAbbrs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      foreach (var book in bible.Books)
      {
        if (CatholicBibleCanon.TryResolve(book.Abbreviation, out var canonical) && canonical is not null)
        {
          presentAbbrs.Add(canonical.Abbreviation);
        }
      }

      missingBooks = CatholicBibleCanon.Books
        .Where(b => !presentAbbrs.Contains(b.Abbreviation))
        .Select(b => b.Abbreviation)
        .ToArray();
    }

    return Result.Success(
      new CorpusValidationReport(
        catechismParagraphCount,
        catechismChunkCount,
        missingParagraphs,
        bibleBookCount,
        bibleChunkCount,
        missingBooks));
  }
}
