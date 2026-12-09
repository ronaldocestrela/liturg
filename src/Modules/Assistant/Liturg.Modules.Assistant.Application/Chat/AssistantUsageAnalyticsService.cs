using System.Runtime.CompilerServices;
using Liturg.Modules.Assistant.Application.Options;
using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Application.Chat;

/// <summary>
/// Implementação do serviço analítico de consumo, custos, ranking, anomalias e exportação CSV de LLM (ADR-0045).
/// </summary>
public sealed class AssistantUsageAnalyticsService(
  ILlmUsageAnalyticsRepository repository,
  AssistantAiOptions options,
  TimeProvider? timeProvider = null) : IAssistantUsageAnalyticsService
{
  private const int DefaultWindowDays = 30;
  private const int DefaultHourlyWindowDays = 7;
  private const int MaxWindowDays = 366;
  private const int MaxHourlyWindowDays = 31;
  private const int DefaultTopUsersLimit = 20;
  private const int MaxTopUsersLimit = 100;
  private const int MaxAnomaliesPageSize = 100;

  private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

  /// <inheritdoc />
  public async Task<Result<LlmUsageOverviewDto>> GetOverviewAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    CancellationToken cancellationToken = default)
  {
    var windowResult = ResolveWindow(fromUtc, toUtc, DefaultWindowDays, MaxWindowDays);
    if (windowResult.IsFailure)
    {
      return Result.Failure<LlmUsageOverviewDto>(windowResult.Error);
    }

    var window = windowResult.Value;
    var snapshotResult = await repository.GetOverviewAsync(window.FromUtc, window.ToUtc, cancellationToken);
    if (snapshotResult.IsFailure)
    {
      return Result.Failure<LlmUsageOverviewDto>(snapshotResult.Error);
    }

    var s = snapshotResult.Value;
    var completed = s.RequestsByOutcome.GetValueOrDefault(LlmUsageOutcomes.Completed, 0);
    var abstentions = s.RequestsByOutcome.GetValueOrDefault(LlmUsageOutcomes.Abstention, 0);
    var injectionBlocked = s.RequestsByOutcome.GetValueOrDefault(LlmUsageOutcomes.RejectedInjection, 0);
    var providerErrors = s.RequestsByOutcome.GetValueOrDefault(LlmUsageOutcomes.ProviderError, 0);

    var answeredDenominator = completed + abstentions;
    var abstentionRate = answeredDenominator > 0
      ? Math.Round((double)abstentions / answeredDenominator, 4, MidpointRounding.AwayFromZero)
      : 0.0;

    return Result.Success(new LlmUsageOverviewDto(
      FromUtc: window.FromUtc,
      ToUtc: window.ToUtc,
      TotalRequests: s.TotalRequests,
      TotalEstimatedCostUsd: s.TotalEstimatedCostUsd,
      InputTokens: s.InputTokens,
      OutputTokens: s.OutputTokens,
      EmbeddingTokens: s.EmbeddingTokens,
      TotalTokens: s.TotalTokens,
      RequestsByOutcome: s.RequestsByOutcome,
      AbstentionCount: abstentions,
      AbstentionRate: abstentionRate,
      PromptInjectionBlockedCount: injectionBlocked,
      ProviderErrorCount: providerErrors,
      AnomalyEventCount: s.AnomalyEventCount,
      AvgRetrievalMs: Math.Round(s.AvgRetrievalMs, 2, MidpointRounding.AwayFromZero),
      P95RetrievalMs: Math.Round(s.P95RetrievalMs, 2, MidpointRounding.AwayFromZero),
      AvgTtftMs: s.AvgTtftMs.HasValue ? Math.Round(s.AvgTtftMs.Value, 2, MidpointRounding.AwayFromZero) : null,
      P95TtftMs: s.P95TtftMs.HasValue ? Math.Round(s.P95TtftMs.Value, 2, MidpointRounding.AwayFromZero) : null));
  }

  /// <inheritdoc />
  public async Task<Result<LlmUsageTimeseriesDto>> GetTimeseriesAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    string? granularity,
    CancellationToken cancellationToken = default)
  {
    var normalizedGranularity = string.IsNullOrWhiteSpace(granularity)
      ? "day"
      : granularity.Trim().ToLowerInvariant();

    LlmUsageTimeGranularity parsedGranularity;
    int defaultDays;
    int maxDays;

    switch (normalizedGranularity)
    {
      case "hour":
        parsedGranularity = LlmUsageTimeGranularity.Hour;
        defaultDays = DefaultHourlyWindowDays;
        maxDays = MaxHourlyWindowDays;
        break;
      case "day":
        parsedGranularity = LlmUsageTimeGranularity.Day;
        defaultDays = DefaultWindowDays;
        maxDays = MaxWindowDays;
        break;
      default:
        return Result.Failure<LlmUsageTimeseriesDto>(ChatErrors.InvalidAnalyticsFilter);
    }

    var windowResult = ResolveWindow(fromUtc, toUtc, defaultDays, maxDays);
    if (windowResult.IsFailure)
    {
      return Result.Failure<LlmUsageTimeseriesDto>(windowResult.Error);
    }

    var window = windowResult.Value;
    var pointsResult = await repository.GetTimeseriesAsync(
      window.FromUtc,
      window.ToUtc,
      parsedGranularity,
      cancellationToken);

    if (pointsResult.IsFailure)
    {
      return Result.Failure<LlmUsageTimeseriesDto>(pointsResult.Error);
    }

    var buckets = pointsResult.Value
      .Select(p => new LlmUsageTimeseriesBucketDto(
        p.BucketStartUtc,
        p.RequestCount,
        p.CompletedCount,
        p.ErrorCount,
        p.TotalTokens,
        p.EstimatedCostUsd))
      .ToList();

    return Result.Success(new LlmUsageTimeseriesDto(
      window.FromUtc,
      window.ToUtc,
      normalizedGranularity,
      buckets));
  }

  /// <inheritdoc />
  public async Task<Result<LlmUsageByModelDto>> GetByModelAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    CancellationToken cancellationToken = default)
  {
    var windowResult = ResolveWindow(fromUtc, toUtc, DefaultWindowDays, MaxWindowDays);
    if (windowResult.IsFailure)
    {
      return Result.Failure<LlmUsageByModelDto>(windowResult.Error);
    }

    var window = windowResult.Value;
    var rowsResult = await repository.GetByModelAsync(window.FromUtc, window.ToUtc, cancellationToken);
    if (rowsResult.IsFailure)
    {
      return Result.Failure<LlmUsageByModelDto>(rowsResult.Error);
    }

    var items = rowsResult.Value
      .Select(r => new LlmUsageByModelItemDto(
        r.Provider,
        r.ChatModel,
        r.EmbeddingModel,
        r.RequestCount,
        r.CompletedCount,
        r.ErrorCount,
        r.InputTokens,
        r.OutputTokens,
        r.EmbeddingTokens,
        r.TotalTokens,
        r.EstimatedCostUsd,
        Math.Round(r.AvgTotalMs, 2, MidpointRounding.AwayFromZero)))
      .ToList();

    return Result.Success(new LlmUsageByModelDto(window.FromUtc, window.ToUtc, items));
  }

  /// <inheritdoc />
  public async Task<Result<LlmUsageTopUsersDto>> GetTopUsersAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    int? limit,
    CancellationToken cancellationToken = default)
  {
    var effectiveLimit = limit ?? DefaultTopUsersLimit;
    if (effectiveLimit is < 1 or > MaxTopUsersLimit)
    {
      return Result.Failure<LlmUsageTopUsersDto>(ChatErrors.InvalidAnalyticsFilter);
    }

    var windowResult = ResolveWindow(fromUtc, toUtc, DefaultWindowDays, MaxWindowDays);
    if (windowResult.IsFailure)
    {
      return Result.Failure<LlmUsageTopUsersDto>(windowResult.Error);
    }

    var window = windowResult.Value;
    var nowUtc = _timeProvider.GetUtcNow();
    var currentMonthStartUtc = new DateTimeOffset(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, TimeSpan.Zero);

    var rowsResult = await repository.GetTopUsersAsync(
      window.FromUtc,
      window.ToUtc,
      currentMonthStartUtc,
      nowUtc,
      effectiveLimit,
      cancellationToken);

    if (rowsResult.IsFailure)
    {
      return Result.Failure<LlmUsageTopUsersDto>(rowsResult.Error);
    }

    var items = rowsResult.Value
      .Select(r =>
      {
        var effectiveMonthlyQuota = r.ActiveMonthlyTokenQuotaOverride ?? options.MonthlyTokenQuotaPerUser;
        var quotaPercent = effectiveMonthlyQuota > 0
          ? Math.Round((double)r.CurrentMonthTokensUsed * 100.0 / effectiveMonthlyQuota, 2, MidpointRounding.AwayFromZero)
          : 0.0;

        return new LlmUsageTopUserItemDto(
          r.UserId,
          r.PeriodRequestCount,
          r.PeriodMessageCount,
          r.PeriodTotalTokens,
          r.PeriodEstimatedCostUsd,
          r.CurrentMonthTokensUsed,
          effectiveMonthlyQuota,
          quotaPercent);
      })
      .ToList();

    return Result.Success(new LlmUsageTopUsersDto(
      window.FromUtc,
      window.ToUtc,
      effectiveLimit,
      items));
  }

  /// <inheritdoc />
  public async Task<Result<LlmUsageAnomaliesPageDto>> GetAnomaliesAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    string? outcome = null,
    string? anomalyFlag = null,
    Guid? userId = null,
    int page = 1,
    int pageSize = 50,
    CancellationToken cancellationToken = default)
  {
    if (page < 1 || pageSize is < 1 or > MaxAnomaliesPageSize)
    {
      return Result.Failure<LlmUsageAnomaliesPageDto>(ChatErrors.InvalidAnalyticsFilter);
    }

    string? normalizedOutcome = null;
    if (!string.IsNullOrWhiteSpace(outcome))
    {
      normalizedOutcome = outcome.Trim().ToLowerInvariant();
      if (!LlmUsageOutcomes.IsValid(normalizedOutcome))
      {
        return Result.Failure<LlmUsageAnomaliesPageDto>(ChatErrors.InvalidAnalyticsFilter);
      }
    }

    var normalizedFlag = string.IsNullOrWhiteSpace(anomalyFlag) ? null : anomalyFlag.Trim();

    var windowResult = ResolveWindow(fromUtc, toUtc, DefaultWindowDays, MaxWindowDays);
    if (windowResult.IsFailure)
    {
      return Result.Failure<LlmUsageAnomaliesPageDto>(windowResult.Error);
    }

    var window = windowResult.Value;
    var pageResult = await repository.GetAnomaliesAsync(
      window.FromUtc,
      window.ToUtc,
      normalizedOutcome,
      normalizedFlag,
      userId,
      page,
      pageSize,
      cancellationToken);

    if (pageResult.IsFailure)
    {
      return Result.Failure<LlmUsageAnomaliesPageDto>(pageResult.Error);
    }

    var p = pageResult.Value;
    var items = p.Items
      .Select(e => new LlmUsageAnomalyItemDto(
        e.Id,
        e.OccurredAtUtc,
        e.UserId,
        e.SessionId,
        e.Provider,
        e.ChatModel,
        e.TotalTokens,
        e.EstimatedCostUsd,
        e.RetrievalMs,
        e.TtftMs,
        e.TotalMs,
        e.Outcome,
        e.AnomalyFlags,
        e.ErrorCode))
      .ToList();

    return Result.Success(new LlmUsageAnomaliesPageDto(
      window.FromUtc,
      window.ToUtc,
      items,
      p.Page,
      p.PageSize,
      p.TotalCount));
  }

  /// <inheritdoc />
  public Result<LlmUsageQueryWindow> ValidateExportWindow(DateTimeOffset? fromUtc, DateTimeOffset? toUtc) =>
    ResolveWindow(fromUtc, toUtc, DefaultWindowDays, MaxWindowDays);

  /// <inheritdoc />
  public async IAsyncEnumerable<LlmUsageExportRowDto> StreamExportRowsAsync(
    DateTimeOffset fromUtc,
    DateTimeOffset toUtc,
    [EnumeratorCancellation] CancellationToken cancellationToken = default)
  {
    await foreach (var row in repository.StreamExportRowsAsync(fromUtc, toUtc, cancellationToken))
    {
      yield return new LlmUsageExportRowDto(
        row.Id,
        row.OccurredAtUtc,
        row.UserId,
        row.SessionId,
        row.Provider,
        row.ChatModel,
        row.EmbeddingModel,
        row.InputTokens,
        row.OutputTokens,
        row.EmbeddingTokens,
        row.TotalTokens,
        row.EstimatedCostUsd,
        row.RetrievalMs,
        row.TtftMs,
        row.TotalMs,
        row.HitsCount,
        row.Outcome,
        row.AnomalyFlags,
        row.ErrorCode);
    }
  }

  private Result<LlmUsageQueryWindow> ResolveWindow(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    int defaultDays,
    int maxDays)
  {
    var effectiveTo = (toUtc ?? _timeProvider.GetUtcNow()).ToUniversalTime();
    var effectiveFrom = (fromUtc ?? effectiveTo.AddDays(-defaultDays)).ToUniversalTime();

    if (effectiveFrom >= effectiveTo)
    {
      return Result.Failure<LlmUsageQueryWindow>(ChatErrors.InvalidAnalyticsFilter);
    }

    if ((effectiveTo - effectiveFrom).TotalDays > maxDays)
    {
      return Result.Failure<LlmUsageQueryWindow>(ChatErrors.InvalidAnalyticsFilter);
    }

    return Result.Success(new LlmUsageQueryWindow(effectiveFrom, effectiveTo));
  }
}
