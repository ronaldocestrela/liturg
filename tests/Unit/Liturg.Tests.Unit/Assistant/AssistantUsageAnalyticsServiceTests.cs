using System.Runtime.CompilerServices;
using Liturg.Modules.Assistant.Application.Chat;
using Liturg.Modules.Assistant.Application.Options;
using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Assistant;

/// <summary>
/// Testes unitários do serviço analítico <see cref="AssistantUsageAnalyticsService"/> (ADR-0045).
/// </summary>
public sealed class AssistantUsageAnalyticsServiceTests
{
  private static readonly DateTimeOffset BaseNow = new(2026, 12, 9, 15, 30, 0, TimeSpan.Zero);

  [Fact]
  public async Task GetOverviewAsync_computes_abstention_rate_guardrail_counts_and_default_30d_window()
  {
    var repo = new FakeLlmUsageAnalyticsRepository
    {
      OverviewSnapshot = new LlmUsageOverviewSnapshot(
        TotalRequests: 14,
        TotalEstimatedCostUsd: 0.425000m,
        InputTokens: 12_000,
        OutputTokens: 3_500,
        EmbeddingTokens: 1_500,
        TotalTokens: 17_000,
        RequestsByOutcome: new Dictionary<string, int>(StringComparer.Ordinal)
        {
          [LlmUsageOutcomes.Completed] = 8,
          [LlmUsageOutcomes.Abstention] = 2,
          [LlmUsageOutcomes.RejectedInjection] = 3,
          [LlmUsageOutcomes.ProviderError] = 1
        },
        AnomalyEventCount: 2,
        AvgRetrievalMs: 42.5,
        P95RetrievalMs: 118.4,
        AvgTtftMs: 280.0,
        P95TtftMs: 640.2)
    };
    var service = new AssistantUsageAnalyticsService(repo, new AssistantAiOptions(), new FixedClock(BaseNow));

    var result = await service.GetOverviewAsync(null, null);

    Assert.True(result.IsSuccess);
    Assert.Equal(BaseNow.AddDays(-30), result.Value.FromUtc);
    Assert.Equal(BaseNow, result.Value.ToUtc);
    Assert.Equal(2, result.Value.AbstentionCount);
    // 2 / (8 + 2) = 0.2
    Assert.Equal(0.2, result.Value.AbstentionRate, precision: 4);
    Assert.Equal(3, result.Value.PromptInjectionBlockedCount);
    Assert.Equal(1, result.Value.ProviderErrorCount);
    Assert.Equal(2, result.Value.AnomalyEventCount);
    Assert.Equal(118.4, result.Value.P95RetrievalMs);
    Assert.Equal(640.2, result.Value.P95TtftMs);
  }

  [Fact]
  public async Task GetOverviewAsync_returns_zero_abstention_rate_when_no_completed_or_abstention_events()
  {
    var repo = new FakeLlmUsageAnalyticsRepository
    {
      OverviewSnapshot = new LlmUsageOverviewSnapshot(
        TotalRequests: 2,
        TotalEstimatedCostUsd: 0m,
        InputTokens: 0,
        OutputTokens: 0,
        EmbeddingTokens: 0,
        TotalTokens: 0,
        RequestsByOutcome: new Dictionary<string, int>(StringComparer.Ordinal)
        {
          [LlmUsageOutcomes.RejectedInjection] = 2
        },
        AnomalyEventCount: 0,
        AvgRetrievalMs: 0,
        P95RetrievalMs: 0,
        AvgTtftMs: null,
        P95TtftMs: null)
    };
    var service = new AssistantUsageAnalyticsService(repo, new AssistantAiOptions(), new FixedClock(BaseNow));

    var result = await service.GetOverviewAsync(BaseNow.AddDays(-1), BaseNow);

    Assert.True(result.IsSuccess);
    Assert.Equal(0.0, result.Value.AbstentionRate);
    Assert.Null(result.Value.AvgTtftMs);
    Assert.Null(result.Value.P95TtftMs);
  }

  [Fact]
  public async Task GetOverviewAsync_rejects_invalid_date_window()
  {
    var service = new AssistantUsageAnalyticsService(
      new FakeLlmUsageAnalyticsRepository(),
      new AssistantAiOptions(),
      new FixedClock(BaseNow));

    var inverted = await service.GetOverviewAsync(BaseNow, BaseNow.AddHours(-1));
    Assert.True(inverted.IsFailure);
    Assert.Equal(ChatErrors.InvalidAnalyticsFilter.Code, inverted.Error.Code);

    var tooLong = await service.GetOverviewAsync(BaseNow.AddDays(-400), BaseNow);
    Assert.True(tooLong.IsFailure);
    Assert.Equal(ChatErrors.InvalidAnalyticsFilter.Code, tooLong.Error.Code);
  }

  [Fact]
  public async Task GetTimeseriesAsync_validates_granularity_and_hourly_window_limit()
  {
    var repo = new FakeLlmUsageAnalyticsRepository();
    var service = new AssistantUsageAnalyticsService(repo, new AssistantAiOptions(), new FixedClock(BaseNow));

    var invalidGranularity = await service.GetTimeseriesAsync(BaseNow.AddDays(-2), BaseNow, "week");
    Assert.True(invalidGranularity.IsFailure);
    Assert.Equal(ChatErrors.InvalidAnalyticsFilter.Code, invalidGranularity.Error.Code);

    var hourlyTooWide = await service.GetTimeseriesAsync(BaseNow.AddDays(-45), BaseNow, "hour");
    Assert.True(hourlyTooWide.IsFailure);
    Assert.Equal(ChatErrors.InvalidAnalyticsFilter.Code, hourlyTooWide.Error.Code);

    // Padrão para hour sem from/to: últimos 7 dias.
    var defaultHourly = await service.GetTimeseriesAsync(null, null, "hour");
    Assert.True(defaultHourly.IsSuccess);
    Assert.Equal("hour", defaultHourly.Value.Granularity);
    Assert.Equal(BaseNow.AddDays(-7), defaultHourly.Value.FromUtc);
    Assert.Equal(LlmUsageTimeGranularity.Hour, repo.LastGranularity);
  }

  [Fact]
  public async Task GetTopUsersAsync_computes_effective_quota_and_percentage_with_and_without_override()
  {
    var userDefault = Guid.NewGuid();
    var userOverride = Guid.NewGuid();
    var repo = new FakeLlmUsageAnalyticsRepository
    {
      TopUsers =
      [
        new LlmUsageTopUserRow(
          UserId: userDefault,
          PeriodRequestCount: 12,
          PeriodMessageCount: 10,
          PeriodTotalTokens: 50_000,
          PeriodEstimatedCostUsd: 0.25m,
          CurrentMonthTokensUsed: 100_000,
          ActiveMonthlyTokenQuotaOverride: null),
        new LlmUsageTopUserRow(
          UserId: userOverride,
          PeriodRequestCount: 20,
          PeriodMessageCount: 18,
          PeriodTotalTokens: 120_000,
          PeriodEstimatedCostUsd: 0.60m,
          CurrentMonthTokensUsed: 250_000,
          ActiveMonthlyTokenQuotaOverride: 500_000)
      ]
    };

    var options = new AssistantAiOptions { MonthlyTokenQuotaPerUser = 200_000 };
    var service = new AssistantUsageAnalyticsService(repo, options, new FixedClock(BaseNow));

    var invalidLimit = await service.GetTopUsersAsync(null, null, 0);
    Assert.True(invalidLimit.IsFailure);

    var result = await service.GetTopUsersAsync(BaseNow.AddDays(-7), BaseNow, 10);

    Assert.True(result.IsSuccess);
    Assert.Equal(10, result.Value.Limit);
    Assert.Equal(2, result.Value.Items.Count);

    var first = result.Value.Items[0];
    Assert.Equal(200_000, first.EffectiveMonthlyTokenQuota);
    Assert.Equal(50.0, first.MonthlyQuotaUsagePercent);

    var second = result.Value.Items[1];
    Assert.Equal(500_000, second.EffectiveMonthlyTokenQuota);
    Assert.Equal(50.0, second.MonthlyQuotaUsagePercent);
  }

  [Fact]
  public async Task GetAnomaliesAsync_validates_outcome_and_pagination()
  {
    var repo = new FakeLlmUsageAnalyticsRepository();
    var service = new AssistantUsageAnalyticsService(repo, new AssistantAiOptions(), new FixedClock(BaseNow));

    var invalidOutcome = await service.GetAnomaliesAsync(null, null, outcome: "unknown_outcome");
    Assert.True(invalidOutcome.IsFailure);

    var invalidPage = await service.GetAnomaliesAsync(null, null, page: 0, pageSize: 20);
    Assert.True(invalidPage.IsFailure);

    var valid = await service.GetAnomaliesAsync(null, null, outcome: LlmUsageOutcomes.ProviderError, page: 1, pageSize: 25);
    Assert.True(valid.IsSuccess);
  }

  [Fact]
  public void ValidateExportWindow_rejects_inverted_and_oversized_ranges()
  {
    var service = new AssistantUsageAnalyticsService(
      new FakeLlmUsageAnalyticsRepository(),
      new AssistantAiOptions(),
      new FixedClock(BaseNow));

    Assert.True(service.ValidateExportWindow(BaseNow, BaseNow).IsFailure);
    Assert.True(service.ValidateExportWindow(BaseNow.AddDays(-367), BaseNow).IsFailure);

    var valid = service.ValidateExportWindow(null, null);
    Assert.True(valid.IsSuccess);
    Assert.Equal(BaseNow.AddDays(-30), valid.Value.FromUtc);
    Assert.Equal(BaseNow, valid.Value.ToUtc);
  }

  private sealed class FixedClock(DateTimeOffset now) : TimeProvider
  {
    public override DateTimeOffset GetUtcNow() => now;
  }

  private sealed class FakeLlmUsageAnalyticsRepository : ILlmUsageAnalyticsRepository
  {
    public LlmUsageOverviewSnapshot OverviewSnapshot { get; set; } = new(
      0, 0m, 0, 0, 0, 0, new Dictionary<string, int>(), 0, 0, 0, null, null);

    public IReadOnlyList<LlmUsageTimeseriesPoint> Timeseries { get; set; } = [];
    public IReadOnlyList<LlmUsageModelBreakdownRow> ByModel { get; set; } = [];
    public IReadOnlyList<LlmUsageTopUserRow> TopUsers { get; set; } = [];
    public LlmUsageAnomalyPage Anomalies { get; set; } = new([], 1, 50, 0);
    public LlmUsageTimeGranularity LastGranularity { get; private set; }

    public Task<Result<LlmUsageOverviewSnapshot>> GetOverviewAsync(
      DateTimeOffset fromUtc,
      DateTimeOffset toUtc,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(OverviewSnapshot));

    public Task<Result<IReadOnlyList<LlmUsageTimeseriesPoint>>> GetTimeseriesAsync(
      DateTimeOffset fromUtc,
      DateTimeOffset toUtc,
      LlmUsageTimeGranularity granularity,
      CancellationToken cancellationToken = default)
    {
      LastGranularity = granularity;
      return Task.FromResult(Result.Success(Timeseries));
    }

    public Task<Result<IReadOnlyList<LlmUsageModelBreakdownRow>>> GetByModelAsync(
      DateTimeOffset fromUtc,
      DateTimeOffset toUtc,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(ByModel));

    public Task<Result<IReadOnlyList<LlmUsageTopUserRow>>> GetTopUsersAsync(
      DateTimeOffset fromUtc,
      DateTimeOffset toUtc,
      DateTimeOffset currentMonthStartUtc,
      DateTimeOffset nowUtc,
      int limit,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(TopUsers));

    public Task<Result<LlmUsageAnomalyPage>> GetAnomaliesAsync(
      DateTimeOffset fromUtc,
      DateTimeOffset toUtc,
      string? outcome,
      string? anomalyFlag,
      Guid? userId,
      int page,
      int pageSize,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(Anomalies));

    public async IAsyncEnumerable<LlmUsageExportRow> StreamExportRowsAsync(
      DateTimeOffset fromUtc,
      DateTimeOffset toUtc,
      [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
      await Task.CompletedTask;
      yield break;
    }
  }
}
