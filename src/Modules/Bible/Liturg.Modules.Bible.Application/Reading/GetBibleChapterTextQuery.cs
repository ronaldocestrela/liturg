using Liturg.Modules.Bible.Application.Challenge;
using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Bible.Application.Reading;

/// <summary>
/// Caso de uso de consulta que retorna os metadados e o texto integral (versículos) de um capítulo canônico da Bíblia Católica.
/// </summary>
/// <param name="textRepository">Repositório de leitura dos capítulos bíblicos.</param>
public sealed class GetBibleChapterTextQuery(IBibleTextRepository textRepository)
{
  /// <summary>
  /// Obtém um capítulo completo pelo seu índice sequencial canônico global (1 a 1.301).
  /// </summary>
  /// <param name="canonicalIndex">Índice canônico global do capítulo (1 a 1.301).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com o texto integral do capítulo ou erro previsível.</returns>
  public async Task<Result<BibleChapterTextDto>> ExecuteByCanonicalIndexAsync(
    int canonicalIndex,
    CancellationToken cancellationToken = default)
  {
    if (canonicalIndex is < 1 or > BibleModule.ExpectedChapterCount)
    {
      return Result.Failure<BibleChapterTextDto>(BibleErrors.InvalidCanonicalChapterIndex);
    }

    var chapter = await textRepository.GetChapterByCanonicalIndexAsync(canonicalIndex, cancellationToken);
    if (chapter is null)
    {
      return Result.Failure<BibleChapterTextDto>(BibleErrors.ChapterNotFound);
    }

    return Result.Success(BibleChallengeSnapshotBuilder.ToChapterTextDto(chapter));
  }

  /// <summary>
  /// Obtém um capítulo completo pela abreviação canônica CNBB do livro e número do capítulo.
  /// </summary>
  /// <param name="bookAbbreviation">Abreviação canônica CNBB do livro (ex.: <c>Gn</c>, <c>Sl</c>, <c>Jo</c>).</param>
  /// <param name="chapterNumber">Número do capítulo dentro do livro (<c>&gt;= 1</c>).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com o texto integral do capítulo ou erro previsível.</returns>
  public async Task<Result<BibleChapterTextDto>> ExecuteByReferenceAsync(
    string bookAbbreviation,
    int chapterNumber,
    CancellationToken cancellationToken = default)
  {
    if (string.IsNullOrWhiteSpace(bookAbbreviation) || chapterNumber <= 0)
    {
      return Result.Failure<BibleChapterTextDto>(BibleErrors.InvalidChapterStructure);
    }

    var chapter = await textRepository.GetChapterByAbbreviationAsync(
      bookAbbreviation.Trim(),
      chapterNumber,
      cancellationToken);

    if (chapter is null)
    {
      return Result.Failure<BibleChapterTextDto>(BibleErrors.ChapterNotFound);
    }

    return Result.Success(BibleChallengeSnapshotBuilder.ToChapterTextDto(chapter));
  }
}
