using Liturg.SharedKernel;

namespace Liturg.Modules.Bible.Domain;

/// <summary>
/// Peso de um capítulo bíblico (em quantidade de versículos) utilizado pelo agendador de leitura.
/// </summary>
/// <param name="CanonicalIndex">Índice canônico global do capítulo (1 a 1.301).</param>
/// <param name="VerseCount">Quantidade total de versículos do capítulo (positivo).</param>
public sealed record BibleChapterWeight(int CanonicalIndex, int VerseCount);

/// <summary>
/// Representa um dia alocado no cronograma de leitura da Bíblia.
/// </summary>
/// <param name="DayNumber">Número sequencial do dia no cronograma (1..D).</param>
/// <param name="CanonicalChapterIndices">Índices canônicos dos capítulos atribuídos a este dia, em ordem canônica.</param>
/// <param name="TotalVerses">Soma de versículos dos capítulos atribuídos a este dia.</param>
public sealed record ScheduledReadingDay(
  int DayNumber,
  IReadOnlyList<int> CanonicalChapterIndices,
  int TotalVerses);

/// <summary>
/// Plano de leitura balanceado produzido pelo <see cref="BibleReadingPlanScheduler"/>.
/// </summary>
/// <param name="Days">Dias alocados em ordem crescente de <see cref="ScheduledReadingDay.DayNumber"/>.</param>
/// <param name="TotalChapters">Quantidade total de capítulos distribuídos no plano.</param>
/// <param name="TotalVerses">Quantidade total de versículos distribuídos no plano.</param>
/// <param name="TargetVersesPerDay">Média alvo de versículos por dia utilizada na otimização.</param>
public sealed record BibleReadingPlan(
  IReadOnlyList<ScheduledReadingDay> Days,
  int TotalChapters,
  int TotalVerses,
  double TargetVersesPerDay);

/// <summary>
/// Motor determinístico puro de balanceamento do Desafio da Bíblia em 1 Ano (ADR-0053).
/// Particiona capítulos contíguos sem nunca dividir um capítulo ao meio, minimizando a soma dos desvios
/// quadráticos em relação à média alvo de versículos por dia por meio de Programação Dinâmica exata.
/// </summary>
public static class BibleReadingPlanScheduler
{
  /// <summary>
  /// Calcula a partição ótima de uma sequência ordenada de capítulos em até <paramref name="totalDays"/> dias.
  /// Quando há menos capítulos que dias (<c>N &lt; D</c>), aloca 1 capítulo por dia nos primeiros <c>N</c> dias.
  /// </summary>
  /// <param name="chapters">Sequência ordenada de capítulos pendentes com seus respectivos pesos em versículos.</param>
  /// <param name="totalDays">Quantidade de dias disponíveis (<c>&gt;= 1</c>).</param>
  /// <returns><see cref="Result{T}"/> com o plano ótimo calculado ou erro de validação.</returns>
  public static Result<BibleReadingPlan> Schedule(
    IReadOnlyList<BibleChapterWeight>? chapters,
    int totalDays)
  {
    if (totalDays < 1)
    {
      return Result.Failure<BibleReadingPlan>(BibleErrors.InvalidScheduleDays);
    }

    if (chapters is null || chapters.Count == 0)
    {
      return Result.Failure<BibleReadingPlan>(BibleErrors.EmptyScheduleChapters);
    }

    var n = chapters.Count;
    var seenIndices = new HashSet<int>(n);
    var prefixSums = new long[n + 1];

    for (var i = 0; i < n; i++)
    {
      var chapter = chapters[i];
      if (chapter is null || chapter.CanonicalIndex <= 0 || chapter.VerseCount <= 0)
      {
        return Result.Failure<BibleReadingPlan>(BibleErrors.InvalidChapterVerseCount);
      }

      if (!seenIndices.Add(chapter.CanonicalIndex))
      {
        return Result.Failure<BibleReadingPlan>(BibleErrors.InvalidChapterStructure);
      }

      prefixSums[i + 1] = prefixSums[i] + chapter.VerseCount;
    }

    var totalVerses = (int)prefixSums[n];
    var effectiveDays = Math.Min(n, totalDays);
    var targetVersesPerDay = totalVerses / (double)effectiveDays;

    // Caso trivial (N <= D ou D == 1): evita alocação de matriz DP.
    if (effectiveDays == n)
    {
      var trivialDays = new ScheduledReadingDay[n];
      for (var i = 0; i < n; i++)
      {
        trivialDays[i] = new ScheduledReadingDay(
          DayNumber: i + 1,
          CanonicalChapterIndices: Array.AsReadOnly([chapters[i].CanonicalIndex]),
          TotalVerses: chapters[i].VerseCount);
      }

      return Result.Success(
        new BibleReadingPlan(
          Array.AsReadOnly(trivialDays),
          TotalChapters: n,
          TotalVerses: totalVerses,
          TargetVersesPerDay: targetVersesPerDay));
    }

    if (effectiveDays == 1)
    {
      var allIndices = new int[n];
      for (var i = 0; i < n; i++)
      {
        allIndices[i] = chapters[i].CanonicalIndex;
      }

      var singleDay = new ScheduledReadingDay(
        DayNumber: 1,
        CanonicalChapterIndices: Array.AsReadOnly(allIndices),
        TotalVerses: totalVerses);

      return Result.Success(
        new BibleReadingPlan(
          Array.AsReadOnly([singleDay]),
          TotalChapters: n,
          TotalVerses: totalVerses,
          TargetVersesPerDay: targetVersesPerDay));
    }

    // Programação Dinâmica exata com otimização Divide & Conquer:
    // Como VerseCount > 0 para todos os capítulos, o custo quadrático ((P[i] - P[j]) - mu)^2
    // satisfaz a desigualdade quadrangular (propriedade de Monge), garantindo monotonicidade
    // do ponto ótimo de corte opt(d, i) <= opt(d, i + 1) e reduzindo o tempo para O(D * N * log N)
    // preservando exatamente o ótimo global.
    var prevDp = new double[n + 1];
    var currDp = new double[n + 1];
    var split = new int[effectiveDays + 1, n + 1];

    Array.Fill(prevDp, double.PositiveInfinity);
    var firstDayMaxI = n - effectiveDays + 1;
    for (var i = 1; i <= firstDayMaxI; i++)
    {
      var diff = prefixSums[i] - targetVersesPerDay;
      prevDp[i] = diff * diff;
      split[1, i] = 0;
    }

    for (var d = 2; d <= effectiveDays; d++)
    {
      Array.Fill(currDp, double.PositiveInfinity);
      var minI = d;
      var maxI = n - (effectiveDays - d);
      var minOpt = d - 1;
      var maxOpt = maxI - 1;

      ComputeLayer(
        d,
        minI,
        maxI,
        minOpt,
        maxOpt,
        prefixSums,
        targetVersesPerDay,
        prevDp,
        currDp,
        split);

      (prevDp, currDp) = (currDp, prevDp);
    }

    // Reconstrução determinística dos intervalos [start..end) para cada dia 1..effectiveDays.
    var days = new ScheduledReadingDay[effectiveDays];
    var end = n;
    for (var d = effectiveDays; d >= 1; d--)
    {
      var start = split[d, end];
      var count = end - start;
      var indices = new int[count];
      for (var k = 0; k < count; k++)
      {
        indices[k] = chapters[start + k].CanonicalIndex;
      }

      var dayVerses = (int)(prefixSums[end] - prefixSums[start]);
      days[d - 1] = new ScheduledReadingDay(
        DayNumber: d,
        CanonicalChapterIndices: Array.AsReadOnly(indices),
        TotalVerses: dayVerses);

      end = start;
    }

    return Result.Success(
      new BibleReadingPlan(
        Array.AsReadOnly(days),
        TotalChapters: n,
        TotalVerses: totalVerses,
        TargetVersesPerDay: targetVersesPerDay));
  }

  private static void ComputeLayer(
    int day,
    int leftI,
    int rightI,
    int optLeft,
    int optRight,
    long[] prefixSums,
    double target,
    double[] prevDp,
    double[] currDp,
    int[,] split)
  {
    if (leftI > rightI)
    {
      return;
    }

    var midI = leftI + ((rightI - leftI) / 2);
    var bestCost = double.PositiveInfinity;
    var bestJ = optLeft;

    var upperJ = Math.Min(midI - 1, optRight);
    var prefixMid = prefixSums[midI];

    for (var j = optLeft; j <= upperJ; j++)
    {
      var prevCost = prevDp[j];
      if (double.IsPositiveInfinity(prevCost))
      {
        continue;
      }

      var diff = (prefixMid - prefixSums[j]) - target;
      var candidate = prevCost + (diff * diff);
      if (candidate < bestCost)
      {
        bestCost = candidate;
        bestJ = j;
      }
    }

    currDp[midI] = bestCost;
    split[day, midI] = bestJ;

    ComputeLayer(day, leftI, midI - 1, optLeft, bestJ, prefixSums, target, prevDp, currDp, split);
    ComputeLayer(day, midI + 1, rightI, bestJ, optRight, prefixSums, target, prevDp, currDp, split);
  }
}
