using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Bible.Application.Challenge;

/// <summary>
/// Caso de uso de consulta que retorna em lote os textos integrais e o estado de conclusão dos capítulos de um dia específico do cronograma.
/// </summary>
/// <param name="challengeRepository">Repositório de ciclos do desafio bíblico.</param>
/// <param name="textRepository">Repositório de leitura dos capítulos bíblicos.</param>
public sealed class GetBibleDayReadingQuery(
  IBibleChallengeRepository challengeRepository,
  IBibleTextRepository textRepository)
{
  /// <summary>
  /// Obtém os capítulos completos (com versículos) e o progresso do dia solicitado do ciclo ativo.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="dayNumber">Número do dia no cronograma atual (<c>&gt;= 1</c>).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com os textos do dia ou erro previsível.</returns>
  public async Task<Result<BibleDayReadingDto>> ExecuteAsync(
    Guid userId,
    int dayNumber,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<BibleDayReadingDto>(BibleErrors.InvalidUserId);
    }

    if (dayNumber <= 0)
    {
      return Result.Failure<BibleDayReadingDto>(BibleErrors.InvalidDayNumber);
    }

    var activeCycle = await challengeRepository.GetActiveCycleByUserIdAsync(userId, cancellationToken);
    if (activeCycle is null)
    {
      return Result.Failure<BibleDayReadingDto>(BibleErrors.ActiveCycleNotFound);
    }

    var scheduleDay = activeCycle.ScheduleDays.FirstOrDefault(d => d.DayNumber == dayNumber);
    if (scheduleDay is null)
    {
      return Result.Failure<BibleDayReadingDto>(BibleErrors.ScheduleDayNotFound);
    }

    var chapters = await textRepository.GetChaptersByCanonicalIndicesAsync(
      scheduleDay.CanonicalChapterIndices,
      cancellationToken);

    var chaptersByIndex = chapters.ToDictionary(c => c.CanonicalIndex);
    var completionDateByIndex = activeCycle.Completions.ToDictionary(
      c => c.CanonicalChapterIndex,
      c => c.CompletedOnDate);

    var contentList = new List<BibleDayChapterContentDto>(scheduleDay.CanonicalChapterIndices.Count);
    var completedCount = 0;

    foreach (var index in scheduleDay.CanonicalChapterIndices)
    {
      if (!chaptersByIndex.TryGetValue(index, out var chapter))
      {
        return Result.Failure<BibleDayReadingDto>(BibleErrors.ChapterNotFound);
      }

      var isCompleted = completionDateByIndex.TryGetValue(index, out var completedDate);
      if (isCompleted)
      {
        completedCount++;
      }

      contentList.Add(
        new BibleDayChapterContentDto(
          Chapter: BibleChallengeSnapshotBuilder.ToChapterTextDto(chapter),
          IsCompleted: isCompleted,
          CompletedOnDate: isCompleted ? completedDate : null));
    }

    return Result.Success(
      new BibleDayReadingDto(
        CycleId: activeCycle.Id,
        DayNumber: scheduleDay.DayNumber,
        ScheduledDate: scheduleDay.ScheduledDate,
        TotalVerses: scheduleDay.TotalVerses,
        IsCompleted: contentList.Count > 0 && completedCount == contentList.Count,
        Chapters: Array.AsReadOnly(contentList.ToArray())));
  }
}
