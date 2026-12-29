using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel.Bible;

namespace Liturg.Tests.Unit.Bible;

/// <summary>
/// Testes unitários de <see cref="BibleChallengeMetricsCalculator"/> cobrindo progresso por livro/Testamento,
/// classificação de ritmo e cálculo de sequência (<i>streak</i>).
/// </summary>
public sealed class BibleChallengeMetricsCalculatorTests
{
  private static readonly DateTimeOffset FixedNowUtc = new(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);

  private static (IReadOnlyList<BibleBook> Books, IReadOnlyList<BibleChapterCatalogEntry> Catalog, IReadOnlyList<BibleChapterWeight> Weights)
    BuildSyntheticCanonicalCatalog()
  {
    // Distribui exatamente 1.301 capítulos entre os 73 livros canônicos oficiais (46 AT + 27 NT).
    var books = new List<BibleBook>(BibleModule.ExpectedBookCount);
    var catalog = new List<BibleChapterCatalogEntry>(BibleModule.ExpectedChapterCount);
    var weights = new List<BibleChapterWeight>(BibleModule.ExpectedChapterCount);

    var canonicalIndex = 1;
    var remainingChapters = BibleModule.ExpectedChapterCount;

    for (var i = 0; i < CatholicBibleCanon.Books.Count; i++)
    {
      var canonBook = CatholicBibleCanon.Books[i];
      var remainingBooks = CatholicBibleCanon.Books.Count - i;
      var chapterCount = i == CatholicBibleCanon.Books.Count - 1
        ? remainingChapters
        : Math.Max(1, remainingChapters / remainingBooks);

      remainingChapters -= chapterCount;
      var bookVerses = 0;

      for (var ch = 1; ch <= chapterCount; ch++)
      {
        var verseCount = 25;
        bookVerses += verseCount;
        catalog.Add(
          new BibleChapterCatalogEntry(
            CanonicalIndex: canonicalIndex,
            BookOrder: canonBook.Order,
            BookAbbreviation: canonBook.Abbreviation,
            BookName: canonBook.CanonicalName,
            Testament: canonBook.Testament,
            ChapterNumber: ch,
            VerseCount: verseCount));
        weights.Add(new BibleChapterWeight(canonicalIndex, verseCount));
        canonicalIndex++;
      }

      books.Add(
        new BibleBook(
          canonBook.Order,
          canonBook.Abbreviation,
          canonBook.CanonicalName,
          canonBook.Testament,
          canonBook.IsDeuterocanonical,
          chapterCount,
          bookVerses));
    }

    return (books, catalog, weights);
  }

  /// <summary>
  /// Garante o cálculo exato de progresso por livro (73 livros) e por Testamento (46 AT / 27 NT).
  /// </summary>
  [Fact]
  public void Calculate_computes_book_and_testament_progress_accurately()
  {
    var (books, catalog, weights) = BuildSyntheticCanonicalCatalog();
    var startDate = new DateOnly(2026, 3, 1);
    var cycle = BibleChallengeCycle.Start(Guid.NewGuid(), startDate, weights, FixedNowUtc).Value;

    // Conclui integralmente Gênesis (livro 1, AT) e Mateus (livro 47, NT).
    foreach (var entry in catalog.Where(c => c.BookOrder is 1 or 47))
    {
      Assert.True(cycle.SetChapterCompletion(entry.CanonicalIndex, true, startDate, FixedNowUtc).IsSuccess);
    }

    var metrics = cycle.CalculateMetrics(startDate, books, catalog);

    Assert.Equal(73, metrics.Books.Count);
    Assert.Equal(46, metrics.OldTestament.TotalBooks);
    Assert.Equal(1, metrics.OldTestament.CompletedBooks);
    Assert.Equal(27, metrics.NewTestament.TotalBooks);
    Assert.Equal(1, metrics.NewTestament.CompletedBooks);

    var genesis = metrics.Books.First(b => b.BookOrder == 1);
    Assert.True(genesis.IsCompleted);
    Assert.Equal(100.0, genesis.CompletionPercentage);

    var matthew = metrics.Books.First(b => b.BookOrder == 47);
    Assert.True(matthew.IsCompleted);
    Assert.Equal(100.0, matthew.CompletionPercentage);

    var exodus = metrics.Books.First(b => b.BookOrder == 2);
    Assert.False(exodus.IsCompleted);
    Assert.Equal(0, exodus.CompletedChapters);
  }

  /// <summary>
  /// Garante a classificação correta de ritmo: <c>EmDia</c>, <c>Adiantado</c>, <c>Atrasado</c> e <c>PrazoVencido</c>.
  /// </summary>
  [Fact]
  public void Calculate_classifies_pace_status_correctly()
  {
    var (books, catalog, weights) = BuildSyntheticCanonicalCatalog();
    var startDate = new DateOnly(2026, 3, 1);
    var cycle = BibleChallengeCycle.Start(Guid.NewGuid(), startDate, weights, FixedNowUtc).Value;

    // No dia de início sem atrasos anteriores: EmDia.
    var dayOneMetrics = cycle.CalculateMetrics(startDate, books, catalog);
    Assert.Equal(BibleChallengePaceStatus.EmDia, dayOneMetrics.PaceStatus);
    Assert.Equal(0, dayOneMetrics.DaysBehind);
    Assert.Equal(0, dayOneMetrics.DaysAhead);

    // Conclui dia 1 e dia 2 no próprio startDate -> Adiantado (1 dia futuro concluído).
    Assert.True(cycle.CompleteDay(1, startDate, FixedNowUtc).IsSuccess);
    Assert.True(cycle.CompleteDay(2, startDate, FixedNowUtc).IsSuccess);
    var aheadMetrics = cycle.CalculateMetrics(startDate, books, catalog);
    Assert.Equal(BibleChallengePaceStatus.Adiantado, aheadMetrics.PaceStatus);
    Assert.Equal(1, aheadMetrics.DaysAhead);
    Assert.Equal(0, aheadMetrics.DaysBehind);

    // Avança 5 dias sem concluir dias 3, 4 e 5 -> Atrasado (3 dias pendentes anteriores a today).
    var lateToday = startDate.AddDays(5);
    var behindMetrics = cycle.CalculateMetrics(lateToday, books, catalog);
    Assert.Equal(BibleChallengePaceStatus.Atrasado, behindMetrics.PaceStatus);
    Assert.Equal(3, behindMetrics.DaysBehind);
    Assert.Equal(0, behindMetrics.DaysAhead);

    // Após TargetEndDate com capítulos pendentes -> PrazoVencido.
    var expiredToday = cycle.TargetEndDate.AddDays(4);
    var expiredMetrics = cycle.CalculateMetrics(expiredToday, books, catalog);
    Assert.Equal(BibleChallengePaceStatus.PrazoVencido, expiredMetrics.PaceStatus);
    Assert.Equal(4, expiredMetrics.DaysBehind);
  }

  /// <summary>
  /// Garante o cálculo de <c>CurrentStreakDays</c> e <c>LongestStreakDays</c>, incluindo preservação
  /// quando o usuário leu ontem mas ainda não leu hoje, e reset após lacuna de 2 dias.
  /// </summary>
  [Fact]
  public void Calculate_computes_current_and_longest_streaks_with_edge_cases()
  {
    var (books, catalog, weights) = BuildSyntheticCanonicalCatalog();
    var startDate = new DateOnly(2026, 3, 1);
    var cycle = BibleChallengeCycle.Start(Guid.NewGuid(), startDate, weights, FixedNowUtc).Value;

    // Sem leituras -> 0 / 0.
    var emptyMetrics = cycle.CalculateMetrics(startDate, books, catalog);
    Assert.Equal(0, emptyMetrics.CurrentStreakDays);
    Assert.Equal(0, emptyMetrics.LongestStreakDays);

    // Sequência de 4 dias: 01, 02, 03, 04 (com múltiplos capítulos no mesmo dia 01).
    Assert.True(cycle.SetChapterCompletion(1, true, new DateOnly(2026, 3, 1), FixedNowUtc).IsSuccess);
    Assert.True(cycle.SetChapterCompletion(2, true, new DateOnly(2026, 3, 1), FixedNowUtc).IsSuccess);
    Assert.True(cycle.SetChapterCompletion(3, true, new DateOnly(2026, 3, 2), FixedNowUtc).IsSuccess);
    Assert.True(cycle.SetChapterCompletion(4, true, new DateOnly(2026, 3, 3), FixedNowUtc).IsSuccess);
    Assert.True(cycle.SetChapterCompletion(5, true, new DateOnly(2026, 3, 4), FixedNowUtc).IsSuccess);

    // Lacuna em 05/03; nova sequência de 2 dias em 06 e 07/03.
    Assert.True(cycle.SetChapterCompletion(6, true, new DateOnly(2026, 3, 6), FixedNowUtc).IsSuccess);
    Assert.True(cycle.SetChapterCompletion(7, true, new DateOnly(2026, 3, 7), FixedNowUtc).IsSuccess);

    // Avaliando em 07/03: current = 2, longest = 4.
    var onDay7 = cycle.CalculateMetrics(new DateOnly(2026, 3, 7), books, catalog);
    Assert.Equal(2, onDay7.CurrentStreakDays);
    Assert.Equal(4, onDay7.LongestStreakDays);

    // Avaliando em 08/03 (leu ontem, ainda não hoje): current preservado = 2, longest = 4.
    var onDay8 = cycle.CalculateMetrics(new DateOnly(2026, 3, 8), books, catalog);
    Assert.Equal(2, onDay8.CurrentStreakDays);
    Assert.Equal(4, onDay8.LongestStreakDays);

    // Avaliando em 09/03 (lacuna de 2 dias sem leitura): current = 0, longest = 4.
    var onDay9 = cycle.CalculateMetrics(new DateOnly(2026, 3, 9), books, catalog);
    Assert.Equal(0, onDay9.CurrentStreakDays);
    Assert.Equal(4, onDay9.LongestStreakDays);
  }
}
