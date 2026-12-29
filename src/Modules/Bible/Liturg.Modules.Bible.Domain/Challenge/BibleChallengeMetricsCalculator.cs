using Liturg.SharedKernel.Bible;

namespace Liturg.Modules.Bible.Domain;

/// <summary>
/// Serviço puro de domínio responsável pelo cálculo de métricas derivadas, ritmo, sequência (<i>streak</i>)
/// e progresso por livro e por Testamento de um <see cref="BibleChallengeCycle"/>.
/// </summary>
public static class BibleChallengeMetricsCalculator
{
  /// <summary>
  /// Calcula o retrato completo de métricas do ciclo na data de referência informada.
  /// </summary>
  /// <param name="cycle">Ciclo do desafio a avaliar.</param>
  /// <param name="today">Data local de referência.</param>
  /// <param name="books">Catálogo dos 73 livros canônicos da Bíblia Católica.</param>
  /// <param name="chapterCatalog">Projeção leve dos capítulos canônicos (1 a 1.301).</param>
  /// <returns>Instância imutável de <see cref="BibleChallengeMetrics"/>.</returns>
  public static BibleChallengeMetrics Calculate(
    BibleChallengeCycle cycle,
    DateOnly today,
    IReadOnlyList<BibleBook> books,
    IReadOnlyList<BibleChapterCatalogEntry> chapterCatalog)
  {
    ArgumentNullException.ThrowIfNull(cycle);
    ArgumentNullException.ThrowIfNull(books);
    ArgumentNullException.ThrowIfNull(chapterCatalog);

    var completedSet = cycle.Completions
      .Select(c => c.CanonicalChapterIndex)
      .ToHashSet();

    var totalChapters = chapterCatalog.Count > 0
      ? chapterCatalog.Count
      : BibleModule.ExpectedChapterCount;

    var completedChapters = Math.Min(completedSet.Count, totalChapters);
    var remainingChapters = Math.Max(0, totalChapters - completedChapters);
    var completionPercentage = ComputePercentage(completedChapters, totalChapters);

    // Mapeia rapidamente o índice canônico para a ordem do livro para contabilizar conclusões por livro em O(N).
    var completedPerBook = new Dictionary<int, int>(BibleModule.ExpectedBookCount);
    foreach (var entry in chapterCatalog)
    {
      if (completedSet.Contains(entry.CanonicalIndex))
      {
        completedPerBook.TryGetValue(entry.BookOrder, out var current);
        completedPerBook[entry.BookOrder] = current + 1;
      }
    }

    var orderedBooks = books.OrderBy(b => b.Order).ToArray();
    var bookProgressList = new BibleBookProgress[orderedBooks.Length];

    var otBooksTotal = 0;
    var otBooksCompleted = 0;
    var otChaptersTotal = 0;
    var otChaptersCompleted = 0;

    var ntBooksTotal = 0;
    var ntBooksCompleted = 0;
    var ntChaptersTotal = 0;
    var ntChaptersCompleted = 0;

    for (var i = 0; i < orderedBooks.Length; i++)
    {
      var book = orderedBooks[i];
      completedPerBook.TryGetValue(book.Order, out var done);
      done = Math.Min(done, book.ChapterCount);
      var isCompleted = book.ChapterCount > 0 && done >= book.ChapterCount;

      bookProgressList[i] = new BibleBookProgress(
        BookOrder: book.Order,
        BookAbbreviation: book.Abbreviation,
        BookName: book.CanonicalName,
        Testament: book.Testament,
        IsDeuterocanonical: book.IsDeuterocanonical,
        CompletedChapters: done,
        TotalChapters: book.ChapterCount,
        CompletionPercentage: ComputePercentage(done, book.ChapterCount),
        IsCompleted: isCompleted);

      if (book.Testament == Testament.OldTestament)
      {
        otBooksTotal++;
        if (isCompleted)
        {
          otBooksCompleted++;
        }

        otChaptersTotal += book.ChapterCount;
        otChaptersCompleted += done;
      }
      else
      {
        ntBooksTotal++;
        if (isCompleted)
        {
          ntBooksCompleted++;
        }

        ntChaptersTotal += book.ChapterCount;
        ntChaptersCompleted += done;
      }
    }

    var oldTestament = new BibleTestamentProgress(
      Testament: Testament.OldTestament,
      Label: Testament.OldTestament.ToPortugueseLabel(),
      CompletedBooks: otBooksCompleted,
      TotalBooks: otBooksTotal,
      CompletedChapters: otChaptersCompleted,
      TotalChapters: otChaptersTotal,
      CompletionPercentage: ComputePercentage(otChaptersCompleted, otChaptersTotal));

    var newTestament = new BibleTestamentProgress(
      Testament: Testament.NewTestament,
      Label: Testament.NewTestament.ToPortugueseLabel(),
      CompletedBooks: ntBooksCompleted,
      TotalBooks: ntBooksTotal,
      CompletedChapters: ntChaptersCompleted,
      TotalChapters: ntChaptersTotal,
      CompletionPercentage: ComputePercentage(ntChaptersCompleted, ntChaptersTotal));

    var completedDays = 0;
    var overdueDays = 0;
    var aheadDays = 0;

    foreach (var day in cycle.ScheduleDays)
    {
      var dayCompleted = day.IsCompletedBy(completedSet);
      if (dayCompleted)
      {
        completedDays++;
        if (day.ScheduledDate > today)
        {
          aheadDays++;
        }
      }
      else if (day.ScheduledDate < today)
      {
        overdueDays++;
      }
    }

    var (paceStatus, daysBehind, daysAhead) = ComputePace(
      cycle.Status,
      cycle.TargetEndDate,
      today,
      remainingChapters,
      overdueDays,
      aheadDays);

    var (currentStreak, longestStreak) = ComputeStreaks(cycle.Completions, today);
    var currentDayNumber = ResolveCurrentDayNumber(cycle.ScheduleDays, completedSet, today);

    return new BibleChallengeMetrics(
      CompletedChapters: completedChapters,
      TotalChapters: totalChapters,
      RemainingChapters: remainingChapters,
      CompletionPercentage: completionPercentage,
      CompletedDays: completedDays,
      TotalScheduledDays: cycle.ScheduleDays.Count,
      PaceStatus: paceStatus,
      DaysBehind: daysBehind,
      DaysAhead: daysAhead,
      CurrentStreakDays: currentStreak,
      LongestStreakDays: longestStreak,
      CurrentDayNumber: currentDayNumber,
      OldTestament: oldTestament,
      NewTestament: newTestament,
      Books: Array.AsReadOnly(bookProgressList));
  }

  private static (BibleChallengePaceStatus Status, int DaysBehind, int DaysAhead) ComputePace(
    BibleChallengeStatus cycleStatus,
    DateOnly targetEndDate,
    DateOnly today,
    int remainingChapters,
    int overdueDays,
    int aheadDays)
  {
    if (cycleStatus == BibleChallengeStatus.Completed || remainingChapters == 0)
    {
      return (BibleChallengePaceStatus.EmDia, 0, 0);
    }

    if (today > targetEndDate)
    {
      return (BibleChallengePaceStatus.PrazoVencido, today.DayNumber - targetEndDate.DayNumber, 0);
    }

    if (overdueDays > 0)
    {
      return (BibleChallengePaceStatus.Atrasado, overdueDays, 0);
    }

    if (aheadDays > 0)
    {
      return (BibleChallengePaceStatus.Adiantado, 0, aheadDays);
    }

    return (BibleChallengePaceStatus.EmDia, 0, 0);
  }

  private static (int CurrentStreak, int LongestStreak) ComputeStreaks(
    IReadOnlyCollection<BibleChapterCompletion> completions,
    DateOnly today)
  {
    if (completions.Count == 0)
    {
      return (0, 0);
    }

    var distinctDates = completions
      .Select(c => c.CompletedOnDate)
      .Distinct()
      .OrderBy(d => d)
      .ToArray();

    var longest = 1;
    var running = 1;
    for (var i = 1; i < distinctDates.Length; i++)
    {
      if (distinctDates[i].DayNumber == distinctDates[i - 1].DayNumber + 1)
      {
        running++;
        if (running > longest)
        {
          longest = running;
        }
      }
      else
      {
        running = 1;
      }
    }

    var dateSet = distinctDates.ToHashSet();

    // Preserva a sequência ativa caso o usuário tenha lido ontem e ainda não tenha lido hoje.
    DateOnly? cursor = null;
    if (dateSet.Contains(today))
    {
      cursor = today;
    }
    else if (dateSet.Contains(today.AddDays(-1)))
    {
      cursor = today.AddDays(-1);
    }

    var current = 0;
    while (cursor.HasValue && dateSet.Contains(cursor.Value))
    {
      current++;
      cursor = cursor.Value.AddDays(-1);
    }

    return (current, longest);
  }

  private static int? ResolveCurrentDayNumber(
    IReadOnlyList<BibleChallengeScheduleDay> scheduleDays,
    HashSet<int> completedSet,
    DateOnly today)
  {
    if (scheduleDays.Count == 0)
    {
      return null;
    }

    foreach (var day in scheduleDays)
    {
      if (day.ScheduledDate == today)
      {
        return day.DayNumber;
      }
    }

    foreach (var day in scheduleDays)
    {
      if (day.ScheduledDate >= today && !day.IsCompletedBy(completedSet))
      {
        return day.DayNumber;
      }
    }

    foreach (var day in scheduleDays)
    {
      if (!day.IsCompletedBy(completedSet))
      {
        return day.DayNumber;
      }
    }

    return scheduleDays[^1].DayNumber;
  }

  private static double ComputePercentage(int completed, int total) =>
    total <= 0 ? 0.0 : Math.Round(completed * 100.0 / total, 2);
}
