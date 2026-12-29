using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel.Bible;
using Xunit;

namespace Liturg.Tests.Unit.Bible;

/// <summary>
/// Testes unitários para o cálculo acumulado (<i>all-time</i>) de conquistas entre múltiplos ciclos do Desafio da Bíblia.
/// </summary>
public sealed class BibleChallengeAllTimeAchievementsTests
{
  /// <summary>
  /// Retorna resumo zerado quando o usuário ainda não possui ciclos registrados.
  /// </summary>
  [Fact]
  public void CalculateAllTimeAchievements_retorna_vazio_quando_nao_ha_ciclos()
  {
    var (books, catalog, _) = BuildSyntheticCanon();

    var summary = BibleChallengeMetricsCalculator.CalculateAllTimeAchievements([], books, catalog);

    Assert.Equal(BibleChallengeAllTimeAchievements.Empty, summary);
  }

  /// <summary>
  /// Preserva livros concluídos, maior sequência e soma de dias concluídos entre um ciclo arquivado e um novo ciclo ativo.
  /// </summary>
  [Fact]
  public void CalculateAllTimeAchievements_agrega_ciclo_arquivado_e_ciclo_ativo()
  {
    var (books, catalog, weights) = BuildSyntheticCanon();
    var userId = Guid.NewGuid();
    var startCycle1 = new DateOnly(2026, 1, 1);

    // Ciclo 1 (arquivado): conclui todos os capítulos dos livros 1..5 (Pentateuco) em 7 dias consecutivos.
    var cycle1 = BibleChallengeCycle.Start(userId, startCycle1, weights, new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero)).Value;
    var pentateuchIndices = catalog.Where(c => c.BookOrder is >= 1 and <= 5).Select(c => c.CanonicalIndex).ToArray();
    for (var i = 0; i < pentateuchIndices.Length; i++)
    {
      var dayOffset = i % 7;
      var readDate = startCycle1.AddDays(dayOffset);
      cycle1.SetChapterCompletion(pentateuchIndices[i], true, readDate, new DateTimeOffset(2026, 1, 1 + dayOffset, 9, 0, 0, TimeSpan.Zero));
    }

    // Também conclui integralmente o Dia 1 e o Dia 2 do ciclo 1.
    cycle1.CompleteDay(1, startCycle1, new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero));
    cycle1.CompleteDay(2, startCycle1.AddDays(1), new DateTimeOffset(2026, 1, 2, 10, 0, 0, TimeSpan.Zero));
    cycle1.Archive(new DateTimeOffset(2026, 2, 1, 10, 0, 0, TimeSpan.Zero));

    // Ciclo 2 (ativo): conclui os 4 Evangelhos (livros 47..50) e o Dia 1.
    var startCycle2 = new DateOnly(2026, 3, 1);
    var cycle2 = BibleChallengeCycle.Start(userId, startCycle2, weights, new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero)).Value;
    var gospelsIndices = catalog.Where(c => c.BookOrder is >= 47 and <= 50).Select(c => c.CanonicalIndex).ToArray();
    foreach (var index in gospelsIndices)
    {
      cycle2.SetChapterCompletion(index, true, startCycle2, new DateTimeOffset(2026, 3, 1, 9, 0, 0, TimeSpan.Zero));
    }

    cycle2.CompleteDay(1, startCycle2, new DateTimeOffset(2026, 3, 1, 10, 0, 0, TimeSpan.Zero));

    var summary = BibleChallengeMetricsCalculator.CalculateAllTimeAchievements([cycle2, cycle1], books, catalog);

    Assert.Equal(5, summary.PentateuchCompletedBooks);
    Assert.Equal(4, summary.GospelsCompletedBooks);
    Assert.Equal(5, summary.OldTestamentCompletedBooks);
    Assert.Equal(4, summary.NewTestamentCompletedBooks);
    Assert.True(summary.TotalCompletedDays >= 3);
    Assert.Equal(7, summary.LongestStreakDays);
    Assert.Equal(0, summary.CompletedCyclesCount);
  }

  /// <summary>
  /// Quando existe ao menos um ciclo concluído (1.301 capítulos), contabiliza todos os 46 livros do AT, 27 do NT e 1 ciclo completo.
  /// </summary>
  [Fact]
  public void CalculateAllTimeAchievements_contabiliza_todos_os_livros_quando_ha_ciclo_concluido()
  {
    var (books, catalog, weights) = BuildSyntheticCanon();
    var userId = Guid.NewGuid();
    var start = new DateOnly(2026, 1, 1);
    var cycle = BibleChallengeCycle.Start(userId, start, weights, new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero)).Value;

    foreach (var entry in catalog)
    {
      cycle.SetChapterCompletion(entry.CanonicalIndex, true, start, new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero));
    }

    Assert.Equal(BibleChallengeStatus.Completed, cycle.Status);

    var summary = BibleChallengeMetricsCalculator.CalculateAllTimeAchievements([cycle], books, catalog);

    Assert.Equal(1, summary.CompletedCyclesCount);
    Assert.Equal(5, summary.PentateuchCompletedBooks);
    Assert.Equal(4, summary.GospelsCompletedBooks);
    Assert.Equal(46, summary.OldTestamentCompletedBooks);
    Assert.Equal(27, summary.NewTestamentCompletedBooks);
    Assert.Equal(365, summary.TotalCompletedDays);
  }

  private static (
    IReadOnlyList<BibleBook> Books,
    IReadOnlyList<BibleChapterCatalogEntry> Catalog,
    IReadOnlyList<BibleChapterWeight> Weights) BuildSyntheticCanon()
  {
    // Distribui exatamente 1.301 capítulos pelos 73 livros canônicos (46 AT + 27 NT).
    var books = new List<BibleBook>(BibleModule.ExpectedBookCount);
    var catalog = new List<BibleChapterCatalogEntry>(BibleModule.ExpectedChapterCount);
    var weights = new List<BibleChapterWeight>(BibleModule.ExpectedChapterCount);

    var remaining = BibleModule.ExpectedChapterCount;
    var canonicalIndex = 1;

    foreach (var canonical in CatholicBibleCanon.Books)
    {
      var booksLeft = BibleModule.ExpectedBookCount - canonical.Order + 1;
      var chapterCount = booksLeft == 1 ? remaining : Math.Max(1, remaining / booksLeft);
      remaining -= chapterCount;

      var bookResult = BibleBook.Create(
        canonical.Order,
        canonical.Abbreviation,
        canonical.CanonicalName,
        canonical.Testament,
        canonical.IsDeuterocanonical,
        chapterCount,
        chapterCount * 20);

      books.Add(bookResult.Value);

      for (var ch = 1; ch <= chapterCount; ch++)
      {
        catalog.Add(new BibleChapterCatalogEntry(
          canonicalIndex,
          canonical.Order,
          canonical.Abbreviation,
          canonical.CanonicalName,
          canonical.Testament,
          ch,
          20));
        weights.Add(new BibleChapterWeight(canonicalIndex, 20));
        canonicalIndex++;
      }
    }

    return (books, catalog, weights);
  }
}
