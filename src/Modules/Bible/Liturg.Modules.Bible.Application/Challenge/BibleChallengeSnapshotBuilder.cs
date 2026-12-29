using Liturg.Modules.Bible.Domain;

namespace Liturg.Modules.Bible.Application.Challenge;

/// <summary>
/// Auxiliar interno de projeção do agregado <see cref="BibleChallengeCycle"/> e entidades bíblicas para DTOs da camada Application.
/// </summary>
internal static class BibleChallengeSnapshotBuilder
{
  public static BibleChapterTextDto ToChapterTextDto(BibleChapter chapter) =>
    new(
      CanonicalIndex: chapter.CanonicalIndex,
      BookOrder: chapter.BookOrder,
      BookAbbreviation: chapter.BookAbbreviation,
      BookName: chapter.BookName,
      ChapterNumber: chapter.ChapterNumber,
      VerseCount: chapter.VerseCount,
      CorpusVersion: chapter.CorpusVersion,
      TranslationName: chapter.TranslationName,
      ContentHash: chapter.ContentHash,
      Verses: chapter.Verses
        .Select(static v => new BibleVerseDto(v.Number, v.Text))
        .ToArray());

  public static BibleChallengeCycleSummaryDto ToCycleSummaryDto(BibleChallengeCycleSummary summary) =>
    new(
      Id: summary.Id,
      Status: summary.Status.ToString(),
      StartDate: summary.StartDate,
      TargetEndDate: summary.TargetEndDate,
      CurrentScheduleVersion: summary.CurrentScheduleVersion,
      RecalculationCount: summary.RecalculationCount,
      CompletedChapters: summary.CompletedChapters,
      TotalChapters: summary.TotalChapters,
      CompletionPercentage: ComputePercentage(summary.CompletedChapters, summary.TotalChapters),
      StartedAtUtc: summary.StartedAtUtc,
      CompletedAtUtc: summary.CompletedAtUtc,
      ArchivedAtUtc: summary.ArchivedAtUtc);

  public static BibleChallengeScheduleDayDto ToScheduleDayDto(
    BibleChallengeScheduleDay day,
    IReadOnlyDictionary<int, BibleChapterCatalogEntry> catalogByIndex,
    IReadOnlyDictionary<int, DateOnly> completionDateByIndex)
  {
    var chapters = new BibleChallengeDayChapterRefDto[day.CanonicalChapterIndices.Count];
    var completedCount = 0;

    for (var i = 0; i < day.CanonicalChapterIndices.Count; i++)
    {
      var index = day.CanonicalChapterIndices[i];
      var isCompleted = completionDateByIndex.TryGetValue(index, out var completedDate);
      if (isCompleted)
      {
        completedCount++;
      }

      if (catalogByIndex.TryGetValue(index, out var entry))
      {
        chapters[i] = new BibleChallengeDayChapterRefDto(
          CanonicalIndex: entry.CanonicalIndex,
          BookOrder: entry.BookOrder,
          BookAbbreviation: entry.BookAbbreviation,
          BookName: entry.BookName,
          ChapterNumber: entry.ChapterNumber,
          VerseCount: entry.VerseCount,
          IsCompleted: isCompleted,
          CompletedOnDate: isCompleted ? completedDate : null);
      }
      else
      {
        chapters[i] = new BibleChallengeDayChapterRefDto(
          CanonicalIndex: index,
          BookOrder: 0,
          BookAbbreviation: string.Empty,
          BookName: string.Empty,
          ChapterNumber: 0,
          VerseCount: 0,
          IsCompleted: isCompleted,
          CompletedOnDate: isCompleted ? completedDate : null);
      }
    }

    return new BibleChallengeScheduleDayDto(
      DayNumber: day.DayNumber,
      ScheduledDate: day.ScheduledDate,
      TotalVerses: day.TotalVerses,
      CompletedChapters: completedCount,
      TotalChapters: chapters.Length,
      IsCompleted: chapters.Length > 0 && completedCount == chapters.Length,
      Chapters: Array.AsReadOnly(chapters));
  }

  public static ActiveBibleChallengeDto BuildActiveChallengeDto(
    BibleChallengeCycle cycle,
    DateOnly referenceDate,
    IReadOnlyList<BibleBook> books,
    IReadOnlyList<BibleChapterCatalogEntry> chapterCatalog,
    IReadOnlyList<BibleChallengeCycleSummary> allUserCycles,
    BibleChallengeAllTimeAchievements? allTimeAchievements = null)
  {
    var metrics = cycle.CalculateMetrics(referenceDate, books, chapterCatalog);
    var catalogByIndex = chapterCatalog.ToDictionary(c => c.CanonicalIndex);
    var completionDateByIndex = cycle.Completions.ToDictionary(
      c => c.CanonicalChapterIndex,
      c => c.CompletedOnDate);

    BibleChallengeScheduleDayDto? todayReading = null;
    if (metrics.CurrentDayNumber.HasValue)
    {
      var currentDay = cycle.ScheduleDays.FirstOrDefault(d => d.DayNumber == metrics.CurrentDayNumber.Value);
      if (currentDay is not null)
      {
        todayReading = ToScheduleDayDto(currentDay, catalogByIndex, completionDateByIndex);
      }
    }

    var activeSummary = new BibleChallengeCycleSummaryDto(
      Id: cycle.Id,
      Status: cycle.Status.ToString(),
      StartDate: cycle.StartDate,
      TargetEndDate: cycle.TargetEndDate,
      CurrentScheduleVersion: cycle.CurrentScheduleVersion,
      RecalculationCount: cycle.RecalculationCount,
      CompletedChapters: metrics.CompletedChapters,
      TotalChapters: metrics.TotalChapters,
      CompletionPercentage: metrics.CompletionPercentage,
      StartedAtUtc: cycle.StartedAtUtc,
      CompletedAtUtc: cycle.CompletedAtUtc,
      ArchivedAtUtc: cycle.ArchivedAtUtc);

    var pace = new BibleChallengePaceDto(
      Status: metrics.PaceStatus.ToString(),
      DaysBehind: metrics.DaysBehind,
      DaysAhead: metrics.DaysAhead,
      CompletedDays: metrics.CompletedDays,
      TotalScheduledDays: metrics.TotalScheduledDays,
      CurrentStreakDays: metrics.CurrentStreakDays,
      LongestStreakDays: metrics.LongestStreakDays,
      IsDeadlineExpired: metrics.PaceStatus == BibleChallengePaceStatus.PrazoVencido);

    var testaments = new BibleTestamentProgressDto[]
    {
      ToTestamentProgressDto(metrics.OldTestament),
      ToTestamentProgressDto(metrics.NewTestament)
    };

    var bookProgress = metrics.Books
      .Select(static b => new BibleBookProgressDto(
        BookOrder: b.BookOrder,
        Abbreviation: b.BookAbbreviation,
        CanonicalName: b.BookName,
        Testament: b.Testament.ToString(),
        IsDeuterocanonical: b.IsDeuterocanonical,
        CompletedChapters: b.CompletedChapters,
        TotalChapters: b.TotalChapters,
        CompletionPercentage: b.CompletionPercentage,
        IsCompleted: b.IsCompleted))
      .ToArray();

    var (previousCyclesCount, completedCyclesCount) = CountHistoricalCycles(allUserCycles);
    var resolvedAchievements = allTimeAchievements ?? BibleChallengeMetricsCalculator.CalculateAllTimeAchievements(
      [cycle],
      books,
      chapterCatalog);

    return new ActiveBibleChallengeDto(
      HasActiveChallenge: true,
      ActiveCycle: activeSummary,
      Pace: pace,
      TodayReading: todayReading,
      TestamentProgress: Array.AsReadOnly(testaments),
      BookProgress: Array.AsReadOnly(bookProgress),
      PreviousCyclesCount: previousCyclesCount,
      CompletedCyclesCount: completedCyclesCount,
      AchievementsSummary: ToAchievementsSummaryDto(resolvedAchievements));
  }

  public static ActiveBibleChallengeDto BuildNoActiveChallengeDto(
    IReadOnlyList<BibleChallengeCycleSummary> allUserCycles,
    BibleChallengeAllTimeAchievements? allTimeAchievements = null)
  {
    var (previousCyclesCount, completedCyclesCount) = CountHistoricalCycles(allUserCycles);
    var resolvedAchievements = allTimeAchievements ?? BibleChallengeAllTimeAchievements.Empty;

    return new ActiveBibleChallengeDto(
      HasActiveChallenge: false,
      ActiveCycle: null,
      Pace: null,
      TodayReading: null,
      TestamentProgress: [],
      BookProgress: [],
      PreviousCyclesCount: previousCyclesCount,
      CompletedCyclesCount: completedCyclesCount,
      AchievementsSummary: ToAchievementsSummaryDto(resolvedAchievements));
  }

  public static BibleChallengeAchievementsSummaryDto ToAchievementsSummaryDto(
    BibleChallengeAllTimeAchievements summary) =>
    new(
      TotalCompletedDays: summary.TotalCompletedDays,
      LongestStreakDays: summary.LongestStreakDays,
      PentateuchCompletedBooks: summary.PentateuchCompletedBooks,
      GospelsCompletedBooks: summary.GospelsCompletedBooks,
      OldTestamentCompletedBooks: summary.OldTestamentCompletedBooks,
      NewTestamentCompletedBooks: summary.NewTestamentCompletedBooks,
      CompletedCyclesCount: summary.CompletedCyclesCount);

  public static double ComputePercentage(int completed, int total) =>
    total <= 0 ? 0.0 : Math.Round(completed * 100.0 / total, 2);

  private static BibleTestamentProgressDto ToTestamentProgressDto(BibleTestamentProgress t) =>
    new(
      Testament: t.Testament.ToString(),
      Label: t.Label,
      CompletedBooks: t.CompletedBooks,
      TotalBooks: t.TotalBooks,
      CompletedChapters: t.CompletedChapters,
      TotalChapters: t.TotalChapters,
      CompletionPercentage: t.CompletionPercentage);

  private static (int PreviousCyclesCount, int CompletedCyclesCount) CountHistoricalCycles(
    IReadOnlyList<BibleChallengeCycleSummary> allUserCycles)
  {
    var previous = 0;
    var completed = 0;
    foreach (var cycle in allUserCycles)
    {
      if (cycle.Status == BibleChallengeStatus.Active)
      {
        continue;
      }

      previous++;
      if (cycle.Status == BibleChallengeStatus.Completed)
      {
        completed++;
      }
    }

    return (previous, completed);
  }
}
