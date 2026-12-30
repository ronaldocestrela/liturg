using System.Globalization;
using Liturg.Modules.Audio.Application.Contracts;
using Liturg.Modules.Audio.Domain.Contracts;
using Liturg.SharedKernel;

namespace Liturg.Modules.Audio.Application.Queries;

/// <summary>
/// Consulta operacional do Backoffice que consolida métricas de cache, consumo mensal ElevenLabs,
/// taxa de cache hit e status da pré-geração diária da Liturgia da Palavra (Fase 5).
/// </summary>
/// <param name="trackRepository">Repositório de faixas de áudio.</param>
/// <param name="usageLedger">Repositório do ledger append-only de uso TTS.</param>
/// <param name="settings">Configurações de orçamento mensal e síntese.</param>
/// <param name="timeProvider">Provedor de relógio UTC.</param>
public sealed class GetAudioBackofficeMetricsQuery(
  IAudioTrackRepository trackRepository,
  ITtsUsageLedgerRepository usageLedger,
  IAudioSynthesisSettings settings,
  TimeProvider timeProvider)
{
  private static readonly TimeZoneInfo BrasiliaTimeZone = ResolveBrasiliaTimeZone();

  /// <summary>
  /// Obtém as métricas consolidadas do mês UTC corrente e o status da pré-geração do dia em Brasília.
  /// </summary>
  /// <param name="recentLimit">Quantidade máxima de faixas recentes retornadas (padrão 20).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com o snapshot de métricas do módulo <c>Audio</c>.</returns>
  public async Task<Result<AudioBackofficeMetricsDto>> ExecuteAsync(
    int recentLimit = 20,
    CancellationToken cancellationToken = default)
  {
    var nowUtc = timeProvider.GetUtcNow();
    var monthStartUtc = new DateTimeOffset(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, TimeSpan.Zero);
    var monthEndUtc = monthStartUtc.AddMonths(1);

    var localNow = TimeZoneInfo.ConvertTime(nowUtc, BrasiliaTimeZone);
    var todayDateKey = DateOnly.FromDateTime(localNow.DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    var todayPrefix = $"liturgy:{todayDateKey}:";

    var cacheSummary = await trackRepository.GetCacheSummaryAsync(todayPrefix, cancellationToken);
    var periodSummary = await usageLedger.GetPeriodSummaryAsync(monthStartUtc, monthEndUtc, cancellationToken);
    var recentTracks = await trackRepository.ListRecentAsync(recentLimit, cancellationToken);

    var cacheHitRate = periodSummary.TotalRequests > 0
      ? Math.Round((double)periodSummary.CacheHits / periodSummary.TotalRequests * 100d, 2, MidpointRounding.AwayFromZero)
      : 0d;

    var budget = Math.Max(0L, settings.MonthlyCharacterBudget);
    var budgetUsagePercent = budget > 0
      ? Math.Round((double)periodSummary.SynthesizedCharacters / budget * 100d, 2, MidpointRounding.AwayFromZero)
      : 0d;

    var prewarmStatus = ResolveTodayPrewarmStatus(cacheSummary.TodayLiturgySections);

    var recentDtos = recentTracks
      .Select(t => new AudioBackofficeTrackItemDto(
        Id: t.Id,
        Scope: t.Scope.ToString(),
        ResourceKey: t.ResourceKey,
        Status: t.Status.ToString(),
        CharacterCount: t.CharacterCount,
        FileSizeBytes: t.FileSizeBytes,
        DurationSeconds: t.DurationSeconds,
        ErrorMessage: t.ErrorMessage,
        CreatedAtUtc: t.CreatedAtUtc,
        LastAccessedAtUtc: t.LastAccessedAtUtc))
      .ToArray();

    return Result.Success(
      new AudioBackofficeMetricsDto(
        MonthStartUtc: monthStartUtc,
        MonthEndUtc: monthEndUtc,
        LiturgyReadyTracks: cacheSummary.LiturgyReadyCount,
        BibleReadyTracks: cacheSummary.BibleReadyCount,
        FreeSampleReadyTracks: cacheSummary.FreeSampleReadyCount,
        FailedTracks: cacheSummary.FailedCount,
        TotalCachedBytes: cacheSummary.TotalFileSizeBytes,
        MonthlySynthesizedCharacters: periodSummary.SynthesizedCharacters,
        MonthlyCharacterBudget: budget,
        MonthlyBudgetUsagePercent: budgetUsagePercent,
        MonthlyEstimatedCostUsd: periodSummary.EstimatedCostUsd,
        MonthlyTotalRequests: periodSummary.TotalRequests,
        MonthlyCacheHits: periodSummary.CacheHits,
        MonthlyCacheMisses: periodSummary.CacheMisses,
        CacheHitRatePercent: cacheHitRate,
        TodayDateKey: todayDateKey,
        TodayLiturgyReadyTracks: cacheSummary.TodayLiturgySections.Count,
        TodayLiturgySections: cacheSummary.TodayLiturgySections,
        TodayPrewarmStatus: prewarmStatus,
        LastDailyPrewarmAtUtc: periodSummary.LastDailyPrewarmAtUtc,
        RecentTracks: Array.AsReadOnly(recentDtos)));
  }

  /// <summary>
  /// Retorna a data atual no fuso horário de Brasília (<c>America/Sao_Paulo</c>).
  /// </summary>
  public DateOnly GetCurrentBrasiliaDate()
  {
    var localNow = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), BrasiliaTimeZone);
    return DateOnly.FromDateTime(localNow.DateTime);
  }

  private static string ResolveTodayPrewarmStatus(IReadOnlyList<string> sections)
  {
    if (sections.Count == 0)
    {
      return "Pendente";
    }

    var set = sections.ToHashSet(StringComparer.OrdinalIgnoreCase);
    var hasMinimumWordSections = set.Contains("first-reading")
      && set.Contains("psalm")
      && set.Contains("gospel");

    return hasMinimumWordSections ? "Pronto" : "Parcial";
  }

  private static TimeZoneInfo ResolveBrasiliaTimeZone()
  {
    try
    {
      return TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
    }
    catch (TimeZoneNotFoundException)
    {
      try
      {
        return TimeZoneInfo.FindSystemTimeZoneById("E. South America Standard Time");
      }
      catch (TimeZoneNotFoundException)
      {
        return TimeZoneInfo.CreateCustomTimeZone("Brasilia", TimeSpan.FromHours(-3), "Horário de Brasília", "BRT");
      }
    }
  }
}
