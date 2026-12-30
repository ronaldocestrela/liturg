using Liturg.Modules.Bible.Application.Ingestion;
using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel;
using Liturg.SharedKernel.Bible;

namespace Liturg.Tests.Unit.Bible;

/// <summary>
/// Testes unitários TDD para o motor determinístico <see cref="BibleReadingPlanScheduler"/>.
/// </summary>
public sealed class BibleReadingPlanSchedulerTests
{
  /// <summary>
  /// Garante que entradas inválidas retornam <see cref="Result{T}"/> de falha sem lançar exceções.
  /// </summary>
  [Fact]
  public void Schedule_returns_validation_failure_for_invalid_inputs()
  {
    var validChapters = new[] { new BibleChapterWeight(1, 20) };

    var zeroDays = BibleReadingPlanScheduler.Schedule(validChapters, 0);
    var negativeDays = BibleReadingPlanScheduler.Schedule(validChapters, -5);
    var nullChapters = BibleReadingPlanScheduler.Schedule(null, 10);
    var emptyChapters = BibleReadingPlanScheduler.Schedule([], 10);
    var zeroVerses = BibleReadingPlanScheduler.Schedule([new BibleChapterWeight(1, 0)], 1);
    var negativeVerses = BibleReadingPlanScheduler.Schedule([new BibleChapterWeight(1, -3)], 1);
    var invalidIndex = BibleReadingPlanScheduler.Schedule([new BibleChapterWeight(0, 10)], 1);
    var duplicateIndex = BibleReadingPlanScheduler.Schedule(
      [new BibleChapterWeight(1, 10), new BibleChapterWeight(1, 15)],
      1);

    Assert.True(zeroDays.IsFailure);
    Assert.Equal(ErrorType.Validation, zeroDays.Error.ErrorType);
    Assert.True(negativeDays.IsFailure);
    Assert.True(nullChapters.IsFailure);
    Assert.True(emptyChapters.IsFailure);
    Assert.True(zeroVerses.IsFailure);
    Assert.True(negativeVerses.IsFailure);
    Assert.True(invalidIndex.IsFailure);
    Assert.True(duplicateIndex.IsFailure);
  }

  /// <summary>
  /// Garante que quando <c>N == D</c>, exatamente 1 capítulo é alocado por dia em ordem canônica.
  /// </summary>
  [Fact]
  public void Schedule_allocates_one_chapter_per_day_when_chapters_equal_days()
  {
    var chapters = Enumerable.Range(1, 7)
      .Select(i => new BibleChapterWeight(i, 15 + i * 3))
      .ToArray();

    var result = BibleReadingPlanScheduler.Schedule(chapters, 7);

    Assert.True(result.IsSuccess);
    Assert.Equal(7, result.Value.Days.Count);
    for (var i = 0; i < 7; i++)
    {
      Assert.Equal(i + 1, result.Value.Days[i].DayNumber);
      Assert.Equal([i + 1], result.Value.Days[i].CanonicalChapterIndices);
      Assert.Equal(chapters[i].VerseCount, result.Value.Days[i].TotalVerses);
    }
  }

  /// <summary>
  /// Garante que quando há menos capítulos restantes que dias (<c>N &lt; D</c>),
  /// aloca 1 capítulo por dia nos primeiros <c>N</c> dias (antecipando a conclusão).
  /// </summary>
  [Fact]
  public void Schedule_allocates_one_chapter_per_day_in_first_N_days_when_fewer_chapters_than_days()
  {
    var chapters = new[]
    {
      new BibleChapterWeight(1299, 21),
      new BibleChapterWeight(1300, 27),
      new BibleChapterWeight(1301, 21)
    };

    var result = BibleReadingPlanScheduler.Schedule(chapters, 10);

    Assert.True(result.IsSuccess);
    Assert.Equal(3, result.Value.Days.Count);
    Assert.Equal([1299], result.Value.Days[0].CanonicalChapterIndices);
    Assert.Equal([1300], result.Value.Days[1].CanonicalChapterIndices);
    Assert.Equal([1301], result.Value.Days[2].CanonicalChapterIndices);
    Assert.Equal(3, result.Value.TotalChapters);
    Assert.Equal(69, result.Value.TotalVerses);
  }

  /// <summary>
  /// Garante que capítulos extremos (como o Salmo 119 com 176 versículos) são isolados em um dia dedicado
  /// pela programação dinâmica, sem nunca quebrar capítulos ao meio.
  /// </summary>
  [Fact]
  public void Schedule_isolates_extreme_chapter_like_psalm_119_on_dedicated_day()
  {
    // 10 capítulos de 20 versículos + Salmo 119 (176 versículos) + 10 capítulos de 20 versículos em 5 dias.
    var chapters = new List<BibleChapterWeight>();
    var idx = 1;
    for (var i = 0; i < 10; i++)
    {
      chapters.Add(new BibleChapterWeight(idx++, 20));
    }

    var psalm119Index = idx++;
    chapters.Add(new BibleChapterWeight(psalm119Index, 176));

    for (var i = 0; i < 10; i++)
    {
      chapters.Add(new BibleChapterWeight(idx++, 20));
    }

    var result = BibleReadingPlanScheduler.Schedule(chapters, 5);

    Assert.True(result.IsSuccess);
    Assert.Equal(5, result.Value.Days.Count);

    var dayWithPsalm119 = Assert.Single(
      result.Value.Days,
      d => d.CanonicalChapterIndices.Contains(psalm119Index));

    Assert.Equal([psalm119Index], dayWithPsalm119.CanonicalChapterIndices);
    Assert.Equal(176, dayWithPsalm119.TotalVerses);
  }

  /// <summary>
  /// Garante que a compressão severa (<c>N &gt;&gt; D</c>, ex.: 400 capítulos em 10 dias) distribui
  /// todos os capítulos de forma equilibrada sem falhar.
  /// </summary>
  [Fact]
  public void Schedule_handles_severe_compression_400_chapters_in_10_days()
  {
    var chapters = Enumerable.Range(1, 400)
      .Select(i => new BibleChapterWeight(i, 15 + (i % 25)))
      .ToArray();

    var result = BibleReadingPlanScheduler.Schedule(chapters, 10);

    Assert.True(result.IsSuccess);
    Assert.Equal(10, result.Value.Days.Count);

    var flattened = result.Value.Days.SelectMany(d => d.CanonicalChapterIndices).ToArray();
    Assert.Equal(Enumerable.Range(1, 400).ToArray(), flattened);
    Assert.All(result.Value.Days, d => Assert.True(d.CanonicalChapterIndices.Count >= 30));
    Assert.Equal(chapters.Sum(c => c.VerseCount), result.Value.Days.Sum(d => d.TotalVerses));
  }

  /// <summary>
  /// Prova que o agendador atinge exatamente o ótimo global de programação dinâmica (menor soma dos desvios quadráticos)
  /// comparando com uma referência O(D * N^2).
  /// </summary>
  [Fact]
  public void Schedule_matches_exact_quadratic_dp_global_optimum()
  {
    var verseCounts = new[]
    {
      31, 25, 24, 26, 32, 22, 24, 22, 29, 32,
      10, 8, 12, 176, 6, 15, 28, 35, 19, 22,
      40, 14, 18, 29, 33, 11, 9, 45, 27, 21,
      16, 19, 24, 30, 12, 50, 23, 17, 26, 20,
      14, 38, 22, 18, 15, 29, 31, 20, 16, 25,
      13, 28, 34, 19, 21, 17, 23, 30, 11, 26
    };

    var chapters = verseCounts
      .Select((v, i) => new BibleChapterWeight(i + 1, v))
      .ToArray();

    const int days = 15;
    var result = BibleReadingPlanScheduler.Schedule(chapters, days);

    Assert.True(result.IsSuccess);
    var target = verseCounts.Sum() / (double)days;
    var actualCost = result.Value.Days.Sum(d => Math.Pow(d.TotalVerses - target, 2));
    var expectedOptimalCost = ComputeReferenceQuadraticDpCost(verseCounts, days);

    Assert.Equal(expectedOptimalCost, actualCost, precision: 6);
  }

  /// <summary>
  /// Valida o plano canônico completo de 1 ano (1.301 capítulos reais de <c>biblia-catolica.json</c> em 365 dias):
  /// todos os 365 dias preenchidos, sem duplicatas ou omissões, ordem canônica preservada e execução determinística.
  /// </summary>
  [Fact]
  public void Schedule_full_canonical_bible_1301_chapters_in_365_days_preserves_all_invariants()
  {
    var chapters = LoadRealBibleChapterWeights();
    Assert.Equal(BibleModule.ExpectedChapterCount, chapters.Count);
    Assert.Equal(BibleModule.ExpectedVerseCount, chapters.Sum(c => c.VerseCount));

    var first = BibleReadingPlanScheduler.Schedule(chapters, BibleModule.DefaultPlanDays);
    var second = BibleReadingPlanScheduler.Schedule(chapters, BibleModule.DefaultPlanDays);

    Assert.True(first.IsSuccess);
    Assert.True(second.IsSuccess);
    Assert.Equal(BibleModule.DefaultPlanDays, first.Value.Days.Count);
    Assert.All(first.Value.Days, d => Assert.NotEmpty(d.CanonicalChapterIndices));
    Assert.All(first.Value.Days, d => Assert.True(d.TotalVerses > 0));

    var allIndices = first.Value.Days.SelectMany(d => d.CanonicalChapterIndices).ToArray();
    Assert.Equal(BibleModule.ExpectedChapterCount, allIndices.Length);
    Assert.Equal(Enumerable.Range(1, BibleModule.ExpectedChapterCount).ToArray(), allIndices);
    Assert.Equal(BibleModule.ExpectedVerseCount, first.Value.Days.Sum(d => d.TotalVerses));

    // Determinismo absoluto entre chamadas.
    for (var i = 0; i < BibleModule.DefaultPlanDays; i++)
    {
      Assert.Equal(first.Value.Days[i].DayNumber, second.Value.Days[i].DayNumber);
      Assert.Equal(first.Value.Days[i].CanonicalChapterIndices, second.Value.Days[i].CanonicalChapterIndices);
      Assert.Equal(first.Value.Days[i].TotalVerses, second.Value.Days[i].TotalVerses);
    }

    // Equilíbrio estatístico: a média é ~95,19 versículos/dia; o desvio padrão deve ficar muito bem controlado (< 20).
    var target = first.Value.TargetVersesPerDay;
    var stdDev = Math.Sqrt(first.Value.Days.Average(d => Math.Pow(d.TotalVerses - target, 2)));
    Assert.True(stdDev < 20.0, $"Desvio padrão esperado < 20 versículos/dia, mas foi {stdDev:F2}.");
  }

  private static double ComputeReferenceQuadraticDpCost(int[] verseCounts, int days)
  {
    var n = verseCounts.Length;
    var prefix = new int[n + 1];
    for (var i = 0; i < n; i++)
    {
      prefix[i + 1] = prefix[i] + verseCounts[i];
    }

    var target = prefix[n] / (double)days;
    var dp = new double[days + 1, n + 1];
    for (var d = 0; d <= days; d++)
    {
      for (var i = 0; i <= n; i++)
      {
        dp[d, i] = double.PositiveInfinity;
      }
    }

    for (var i = 1; i <= n - days + 1; i++)
    {
      var diff = prefix[i] - target;
      dp[1, i] = diff * diff;
    }

    for (var d = 2; d <= days; d++)
    {
      var maxI = n - (days - d);
      for (var i = d; i <= maxI; i++)
      {
        for (var j = d - 1; j < i; j++)
        {
          var diff = (prefix[i] - prefix[j]) - target;
          var candidate = dp[d - 1, j] + diff * diff;
          if (candidate < dp[d, i])
          {
            dp[d, i] = candidate;
          }
        }
      }
    }

    return dp[days, n];
  }

  private static IReadOnlyList<BibleChapterWeight> LoadRealBibleChapterWeights()
  {
    var jsonPath = FindRepositoryFile("docs/data_fonts/biblia-catolica.json");
    var bytes = File.ReadAllBytes(jsonPath);
    var docResult = BibleCorpusJsonSerializer.Deserialize(bytes);
    Assert.True(docResult.IsSuccess);

    var weights = new List<BibleChapterWeight>(BibleModule.ExpectedChapterCount);
    var canonicalIndex = 1;

    var orderedBooks = docResult.Value.Books
      .Select(b =>
      {
        Assert.True(CatholicBibleCanon.TryResolve(b.Abbreviation, out var canonical) && canonical is not null);
        return (Canonical: canonical!, Book: b);
      })
      .OrderBy(x => x.Canonical.Order);

    foreach (var (_, book) in orderedBooks)
    {
      foreach (var chapter in book.Chapters.OrderBy(c => c.Number))
      {
        weights.Add(new BibleChapterWeight(canonicalIndex++, chapter.Verses.Count));
      }
    }

    return weights;
  }

  internal static string FindRepositoryFile(string relativePath)
  {
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null)
    {
      var candidate = Path.Combine(dir.FullName, relativePath);
      if (File.Exists(candidate))
      {
        return candidate;
      }

      dir = dir.Parent;
    }

    throw new FileNotFoundException($"Arquivo de repositório não encontrado: {relativePath}");
  }
}
