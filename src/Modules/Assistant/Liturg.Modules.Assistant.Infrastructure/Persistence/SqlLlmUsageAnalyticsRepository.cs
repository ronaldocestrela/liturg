using System.Runtime.CompilerServices;
using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Assistant.Infrastructure.Persistence;

/// <summary>
/// Repositório SQL Server (EF Core) somente leitura para agregações analíticas e streaming CSV sobre <c>assistant.LlmUsageEvents</c> (ADR-0045).
/// </summary>
public sealed class SqlLlmUsageAnalyticsRepository(AssistantDbContext dbContext)
  : ILlmUsageAnalyticsRepository
{
  /// <inheritdoc />
  public async Task<Result<LlmUsageOverviewSnapshot>> GetOverviewAsync(
    DateTimeOffset fromUtc,
    DateTimeOffset toUtc,
    CancellationToken cancellationToken = default)
  {
    try
    {
      var baseQuery = dbContext.LlmUsageEvents
        .AsNoTracking()
        .Where(e => e.OccurredAtUtc >= fromUtc && e.OccurredAtUtc <= toUtc);

      var aggregate = await baseQuery
        .GroupBy(_ => 1)
        .Select(g => new
        {
          TotalRequests = g.Count(),
          TotalEstimatedCostUsd = g.Sum(e => e.EstimatedCostUsd),
          InputTokens = g.Sum(e => (long)e.InputTokens),
          OutputTokens = g.Sum(e => (long)e.OutputTokens),
          EmbeddingTokens = g.Sum(e => (long)e.EmbeddingTokens),
          TotalTokens = g.Sum(e => (long)e.TotalTokens),
          AnomalyEventCount = g.Count(e => e.AnomalyFlags != null),
          AvgRetrievalMs = g.Average(e => e.RetrievalMs),
          AvgTtftMs = g.Average(e => e.TtftMs)
        })
        .FirstOrDefaultAsync(cancellationToken);

      if (aggregate is null || aggregate.TotalRequests == 0)
      {
        return Result.Success(new LlmUsageOverviewSnapshot(
          TotalRequests: 0,
          TotalEstimatedCostUsd: 0m,
          InputTokens: 0,
          OutputTokens: 0,
          EmbeddingTokens: 0,
          TotalTokens: 0,
          RequestsByOutcome: new Dictionary<string, int>(StringComparer.Ordinal),
          AnomalyEventCount: 0,
          AvgRetrievalMs: 0,
          P95RetrievalMs: 0,
          AvgTtftMs: null,
          P95TtftMs: null));
      }

      var outcomeRows = await baseQuery
        .GroupBy(e => e.Outcome)
        .Select(g => new { Outcome = g.Key, Count = g.Count() })
        .ToListAsync(cancellationToken);

      var requestsByOutcome = new Dictionary<string, int>(StringComparer.Ordinal);
      foreach (var row in outcomeRows)
      {
        requestsByOutcome[row.Outcome] = row.Count;
      }

      // Percentil 95 calculado nativamente no SQL Server (PERCENTILE_CONT) para evitar materializar amostras em memória.
      var p95Retrieval = await dbContext.Database
        .SqlQuery<double?>(
          $"""
           SELECT TOP (1)
             PERCENTILE_CONT(0.95) WITHIN GROUP (ORDER BY [RetrievalMs]) OVER () AS [Value]
           FROM [assistant].[LlmUsageEvents]
           WHERE [OccurredAtUtc] >= {fromUtc} AND [OccurredAtUtc] <= {toUtc}
           """)
        .FirstOrDefaultAsync(cancellationToken) ?? 0.0;

      var p95Ttft = await dbContext.Database
        .SqlQuery<double?>(
          $"""
           SELECT TOP (1)
             PERCENTILE_CONT(0.95) WITHIN GROUP (ORDER BY [TtftMs]) OVER () AS [Value]
           FROM [assistant].[LlmUsageEvents]
           WHERE [OccurredAtUtc] >= {fromUtc} AND [OccurredAtUtc] <= {toUtc} AND [TtftMs] IS NOT NULL
           """)
        .FirstOrDefaultAsync(cancellationToken);

      return Result.Success(new LlmUsageOverviewSnapshot(
        TotalRequests: aggregate.TotalRequests,
        TotalEstimatedCostUsd: aggregate.TotalEstimatedCostUsd,
        InputTokens: aggregate.InputTokens,
        OutputTokens: aggregate.OutputTokens,
        EmbeddingTokens: aggregate.EmbeddingTokens,
        TotalTokens: aggregate.TotalTokens,
        RequestsByOutcome: requestsByOutcome,
        AnomalyEventCount: aggregate.AnomalyEventCount,
        AvgRetrievalMs: aggregate.AvgRetrievalMs,
        P95RetrievalMs: p95Retrieval,
        AvgTtftMs: aggregate.AvgTtftMs,
        P95TtftMs: p95Ttft));
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      return Result.Failure<LlmUsageOverviewSnapshot>(ChatErrors.PersistenceFailure);
    }
  }

  /// <inheritdoc />
  public async Task<Result<IReadOnlyList<LlmUsageTimeseriesPoint>>> GetTimeseriesAsync(
    DateTimeOffset fromUtc,
    DateTimeOffset toUtc,
    LlmUsageTimeGranularity granularity,
    CancellationToken cancellationToken = default)
  {
    try
    {
      var baseQuery = dbContext.LlmUsageEvents
        .AsNoTracking()
        .Where(e => e.OccurredAtUtc >= fromUtc && e.OccurredAtUtc <= toUtc);

      if (granularity == LlmUsageTimeGranularity.Hour)
      {
        var hourlyRows = await baseQuery
          .GroupBy(e => new
          {
            e.OccurredAtUtc.Year,
            e.OccurredAtUtc.Month,
            e.OccurredAtUtc.Day,
            e.OccurredAtUtc.Hour
          })
          .Select(g => new
          {
            g.Key.Year,
            g.Key.Month,
            g.Key.Day,
            g.Key.Hour,
            RequestCount = g.Count(),
            CompletedCount = g.Count(e => e.Outcome == LlmUsageOutcomes.Completed),
            ErrorCount = g.Count(e => e.Outcome == LlmUsageOutcomes.ProviderError || e.Outcome == LlmUsageOutcomes.RejectedInjection),
            TotalTokens = g.Sum(e => (long)e.TotalTokens),
            EstimatedCostUsd = g.Sum(e => e.EstimatedCostUsd)
          })
          .OrderBy(r => r.Year)
          .ThenBy(r => r.Month)
          .ThenBy(r => r.Day)
          .ThenBy(r => r.Hour)
          .ToListAsync(cancellationToken);

        IReadOnlyList<LlmUsageTimeseriesPoint> hourlyPoints = hourlyRows
          .Select(r => new LlmUsageTimeseriesPoint(
            new DateTimeOffset(r.Year, r.Month, r.Day, r.Hour, 0, 0, TimeSpan.Zero),
            r.RequestCount,
            r.CompletedCount,
            r.ErrorCount,
            r.TotalTokens,
            r.EstimatedCostUsd))
          .ToList();

        return Result.Success(hourlyPoints);
      }

      var dailyRows = await baseQuery
        .GroupBy(e => new
        {
          e.OccurredAtUtc.Year,
          e.OccurredAtUtc.Month,
          e.OccurredAtUtc.Day
        })
        .Select(g => new
        {
          g.Key.Year,
          g.Key.Month,
          g.Key.Day,
          RequestCount = g.Count(),
          CompletedCount = g.Count(e => e.Outcome == LlmUsageOutcomes.Completed),
          ErrorCount = g.Count(e => e.Outcome == LlmUsageOutcomes.ProviderError || e.Outcome == LlmUsageOutcomes.RejectedInjection),
          TotalTokens = g.Sum(e => (long)e.TotalTokens),
          EstimatedCostUsd = g.Sum(e => e.EstimatedCostUsd)
        })
        .OrderBy(r => r.Year)
        .ThenBy(r => r.Month)
        .ThenBy(r => r.Day)
        .ToListAsync(cancellationToken);

      IReadOnlyList<LlmUsageTimeseriesPoint> dailyPoints = dailyRows
        .Select(r => new LlmUsageTimeseriesPoint(
          new DateTimeOffset(r.Year, r.Month, r.Day, 0, 0, 0, TimeSpan.Zero),
          r.RequestCount,
          r.CompletedCount,
          r.ErrorCount,
          r.TotalTokens,
          r.EstimatedCostUsd))
        .ToList();

      return Result.Success(dailyPoints);
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      return Result.Failure<IReadOnlyList<LlmUsageTimeseriesPoint>>(ChatErrors.PersistenceFailure);
    }
  }

  /// <inheritdoc />
  public async Task<Result<IReadOnlyList<LlmUsageModelBreakdownRow>>> GetByModelAsync(
    DateTimeOffset fromUtc,
    DateTimeOffset toUtc,
    CancellationToken cancellationToken = default)
  {
    try
    {
      var rows = await dbContext.LlmUsageEvents
        .AsNoTracking()
        .Where(e => e.OccurredAtUtc >= fromUtc && e.OccurredAtUtc <= toUtc)
        .GroupBy(e => new { e.Provider, e.ChatModel, e.EmbeddingModel })
        .Select(g => new
        {
          g.Key.Provider,
          g.Key.ChatModel,
          g.Key.EmbeddingModel,
          RequestCount = g.Count(),
          CompletedCount = g.Count(e => e.Outcome == LlmUsageOutcomes.Completed),
          ErrorCount = g.Count(e => e.Outcome == LlmUsageOutcomes.ProviderError),
          InputTokens = g.Sum(e => (long)e.InputTokens),
          OutputTokens = g.Sum(e => (long)e.OutputTokens),
          EmbeddingTokens = g.Sum(e => (long)e.EmbeddingTokens),
          TotalTokens = g.Sum(e => (long)e.TotalTokens),
          EstimatedCostUsd = g.Sum(e => e.EstimatedCostUsd),
          AvgTotalMs = g.Average(e => e.TotalMs)
        })
        .OrderByDescending(r => r.EstimatedCostUsd)
        .ThenByDescending(r => r.TotalTokens)
        .ToListAsync(cancellationToken);

      IReadOnlyList<LlmUsageModelBreakdownRow> result = rows
        .Select(r => new LlmUsageModelBreakdownRow(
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
          r.AvgTotalMs))
        .ToList();

      return Result.Success(result);
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      return Result.Failure<IReadOnlyList<LlmUsageModelBreakdownRow>>(ChatErrors.PersistenceFailure);
    }
  }

  /// <inheritdoc />
  public async Task<Result<IReadOnlyList<LlmUsageTopUserRow>>> GetTopUsersAsync(
    DateTimeOffset fromUtc,
    DateTimeOffset toUtc,
    DateTimeOffset currentMonthStartUtc,
    DateTimeOffset nowUtc,
    int limit,
    CancellationToken cancellationToken = default)
  {
    try
    {
      var quotaOutcomes = LlmUsageOutcomes.QuotaCountedOutcomes;

      var topRows = await dbContext.LlmUsageEvents
        .AsNoTracking()
        .Where(e => e.OccurredAtUtc >= fromUtc && e.OccurredAtUtc <= toUtc)
        .GroupBy(e => e.UserId)
        .Select(g => new
        {
          UserId = g.Key,
          PeriodRequestCount = g.Count(),
          PeriodMessageCount = g.Count(e => quotaOutcomes.Contains(e.Outcome)),
          PeriodTotalTokens = g.Sum(e => (long)e.TotalTokens),
          PeriodEstimatedCostUsd = g.Sum(e => e.EstimatedCostUsd)
        })
        .OrderByDescending(r => r.PeriodEstimatedCostUsd)
        .ThenByDescending(r => r.PeriodTotalTokens)
        .Take(limit)
        .ToListAsync(cancellationToken);

      if (topRows.Count == 0)
      {
        return Result.Success<IReadOnlyList<LlmUsageTopUserRow>>([]);
      }

      var userIds = topRows.Select(r => r.UserId).ToArray();

      var monthlyTokensByUser = await dbContext.LlmUsageEvents
        .AsNoTracking()
        .Where(e => userIds.Contains(e.UserId)
                    && quotaOutcomes.Contains(e.Outcome)
                    && e.OccurredAtUtc >= currentMonthStartUtc)
        .GroupBy(e => e.UserId)
        .Select(g => new
        {
          UserId = g.Key,
          MonthlyTokens = g.Sum(e => (long)e.TotalTokens)
        })
        .ToDictionaryAsync(x => x.UserId, x => x.MonthlyTokens, cancellationToken);

      var activeOverridesByUser = await dbContext.LlmQuotaOverrides
        .AsNoTracking()
        .Where(o => userIds.Contains(o.UserId)
                    && o.MonthlyTokenQuota != null
                    && (o.ExpiresAtUtc == null || o.ExpiresAtUtc > nowUtc))
        .ToDictionaryAsync(o => o.UserId, o => o.MonthlyTokenQuota, cancellationToken);

      IReadOnlyList<LlmUsageTopUserRow> result = topRows
        .Select(r => new LlmUsageTopUserRow(
          UserId: r.UserId,
          PeriodRequestCount: r.PeriodRequestCount,
          PeriodMessageCount: r.PeriodMessageCount,
          PeriodTotalTokens: r.PeriodTotalTokens,
          PeriodEstimatedCostUsd: r.PeriodEstimatedCostUsd,
          CurrentMonthTokensUsed: monthlyTokensByUser.GetValueOrDefault(r.UserId, 0L),
          ActiveMonthlyTokenQuotaOverride: activeOverridesByUser.GetValueOrDefault(r.UserId)))
        .ToList();

      return Result.Success(result);
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      return Result.Failure<IReadOnlyList<LlmUsageTopUserRow>>(ChatErrors.PersistenceFailure);
    }
  }

  /// <inheritdoc />
  public async Task<Result<LlmUsageAnomalyPage>> GetAnomaliesAsync(
    DateTimeOffset fromUtc,
    DateTimeOffset toUtc,
    string? outcome,
    string? anomalyFlag,
    Guid? userId,
    int page,
    int pageSize,
    CancellationToken cancellationToken = default)
  {
    try
    {
      var query = dbContext.LlmUsageEvents
        .AsNoTracking()
        .Where(e => e.OccurredAtUtc >= fromUtc
                    && e.OccurredAtUtc <= toUtc
                    && (e.AnomalyFlags != null
                        || e.Outcome == LlmUsageOutcomes.ProviderError
                        || e.Outcome == LlmUsageOutcomes.RejectedInjection));

      if (!string.IsNullOrWhiteSpace(outcome))
      {
        query = query.Where(e => e.Outcome == outcome);
      }

      if (!string.IsNullOrWhiteSpace(anomalyFlag))
      {
        query = query.Where(e => e.AnomalyFlags != null && e.AnomalyFlags.Contains(anomalyFlag));
      }

      if (userId.HasValue && userId.Value != Guid.Empty)
      {
        query = query.Where(e => e.UserId == userId.Value);
      }

      var totalCount = await query.CountAsync(cancellationToken);

      var items = await query
        .OrderByDescending(e => e.OccurredAtUtc)
        .ThenByDescending(e => e.Id)
        .Skip((page - 1) * pageSize)
        .Take(pageSize)
        .Select(e => new LlmUsageAnomalyItem(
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
        .ToListAsync(cancellationToken);

      return Result.Success(new LlmUsageAnomalyPage(items, page, pageSize, totalCount));
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      return Result.Failure<LlmUsageAnomalyPage>(ChatErrors.PersistenceFailure);
    }
  }

  /// <inheritdoc />
  public async IAsyncEnumerable<LlmUsageExportRow> StreamExportRowsAsync(
    DateTimeOffset fromUtc,
    DateTimeOffset toUtc,
    [EnumeratorCancellation] CancellationToken cancellationToken = default)
  {
    var stream = dbContext.LlmUsageEvents
      .AsNoTracking()
      .Where(e => e.OccurredAtUtc >= fromUtc && e.OccurredAtUtc <= toUtc)
      .OrderBy(e => e.OccurredAtUtc)
      .ThenBy(e => e.Id)
      .Select(e => new LlmUsageExportRow(
        e.Id,
        e.OccurredAtUtc,
        e.UserId,
        e.SessionId,
        e.Provider,
        e.ChatModel,
        e.EmbeddingModel,
        e.InputTokens,
        e.OutputTokens,
        e.EmbeddingTokens,
        e.TotalTokens,
        e.EstimatedCostUsd,
        e.RetrievalMs,
        e.TtftMs,
        e.TotalMs,
        e.HitsCount,
        e.Outcome,
        e.AnomalyFlags,
        e.ErrorCode))
      .AsAsyncEnumerable();

    await foreach (var row in stream.WithCancellation(cancellationToken))
    {
      yield return row;
    }
  }
}
