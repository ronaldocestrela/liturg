using Liturg.Modules.Audio.Application.Contracts;
using Liturg.Modules.Bible.Application.Challenge;
using Liturg.Modules.Bible.Application.Reading;
using Liturg.SharedKernel;

namespace Liturg.Modules.Audio.Infrastructure.Sources;

/// <summary>
/// Adaptador cross-module que consome os casos de uso públicos de <c>Liturg.Modules.Bible.Application</c>
/// sem acessar <c>BibleDbContext</c> ou a camada de infraestrutura de <c>Bible</c>.
/// </summary>
/// <param name="chapterTextQuery">Consulta pública de capítulo bíblico por índice canônico.</param>
/// <param name="dayReadingQuery">Consulta pública dos capítulos do dia no ciclo ativo do usuário.</param>
/// <param name="standardPlanRangeQuery">Consulta pública de intervalo de dias no plano padrão de 365 dias.</param>
public sealed class BibleAudioSourceAdapter(
  GetBibleChapterTextQuery chapterTextQuery,
  GetBibleDayReadingQuery dayReadingQuery,
  GetBibleStandardPlanDayRangeQuery standardPlanRangeQuery) : IBibleAudioSource
{
  /// <inheritdoc />
  public async Task<Result<BibleChapterAudioSource>> GetChapterAsync(
    int canonicalIndex,
    CancellationToken cancellationToken = default)
  {
    var result = await chapterTextQuery.ExecuteByCanonicalIndexAsync(canonicalIndex, cancellationToken);
    if (result.IsFailure)
    {
      return Result.Failure<BibleChapterAudioSource>(result.Error);
    }

    return Result.Success(ToChapterAudioSource(result.Value));
  }

  /// <inheritdoc />
  public async Task<Result<BibleDayAudioSource>> GetUserDayAsync(
    Guid userId,
    int dayNumber,
    CancellationToken cancellationToken = default)
  {
    var result = await dayReadingQuery.ExecuteAsync(userId, dayNumber, cancellationToken);
    if (result.IsFailure)
    {
      return Result.Failure<BibleDayAudioSource>(result.Error);
    }

    var dto = result.Value;
    var chapters = dto.Chapters
      .Select(c => ToChapterAudioSource(c.Chapter))
      .ToArray();

    return Result.Success(
      new BibleDayAudioSource(
        DayNumber: dto.DayNumber,
        ScheduledDate: dto.ScheduledDate,
        Chapters: Array.AsReadOnly(chapters)));
  }

  /// <inheritdoc />
  public Task<Result<IReadOnlyList<int>>> GetStandardPlanChaptersForDaysAsync(
    int fromDay,
    int toDay,
    CancellationToken cancellationToken = default) =>
    standardPlanRangeQuery.ExecuteAsync(fromDay, toDay, cancellationToken);

  private static BibleChapterAudioSource ToChapterAudioSource(BibleChapterTextDto chapter) =>
    new(
      CanonicalIndex: chapter.CanonicalIndex,
      BookAbbreviation: chapter.BookAbbreviation,
      BookName: chapter.BookName,
      ChapterNumber: chapter.ChapterNumber,
      Verses: Array.AsReadOnly(chapter.Verses.OrderBy(v => v.Number).Select(v => v.Text).ToArray()));
}
