using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Assistant.Infrastructure.Persistence;

/// <summary>
/// Repositório SQL Server (EF Core) para overrides individuais de cota e métricas operacionais do Assistente (ADR-0044).
/// </summary>
public sealed class SqlAssistantQuotaOverrideRepository(AssistantDbContext dbContext)
  : IAssistantQuotaOverrideRepository
{
  /// <inheritdoc />
  public async Task<Result<LlmQuotaOverride?>> GetByUserIdAsync(
    Guid userId,
    CancellationToken cancellationToken = default)
  {
    try
    {
      var entity = await dbContext.LlmQuotaOverrides
        .AsNoTracking()
        .FirstOrDefaultAsync(e => e.UserId == userId, cancellationToken);

      if (entity is null)
      {
        return Result.Success<LlmQuotaOverride?>(null);
      }

      return Result.Success<LlmQuotaOverride?>(new LlmQuotaOverride(
        entity.UserId,
        entity.DailyMessageQuota,
        entity.MonthlyTokenQuota,
        entity.ExpiresAtUtc,
        entity.Reason,
        entity.UpdatedAtUtc,
        entity.UpdatedByUserId));
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      return Result.Failure<LlmQuotaOverride?>(ChatErrors.PersistenceFailure);
    }
  }

  /// <inheritdoc />
  public async Task<Result> UpsertAsync(
    LlmQuotaOverride quotaOverride,
    CancellationToken cancellationToken = default)
  {
    try
    {
      var existing = await dbContext.LlmQuotaOverrides
        .FirstOrDefaultAsync(e => e.UserId == quotaOverride.UserId, cancellationToken);

      if (existing is null)
      {
        dbContext.LlmQuotaOverrides.Add(new LlmQuotaOverrideEntity
        {
          UserId = quotaOverride.UserId,
          DailyMessageQuota = quotaOverride.DailyMessageQuota,
          MonthlyTokenQuota = quotaOverride.MonthlyTokenQuota,
          ExpiresAtUtc = quotaOverride.ExpiresAtUtc,
          Reason = quotaOverride.Reason,
          UpdatedAtUtc = quotaOverride.UpdatedAtUtc,
          UpdatedByUserId = quotaOverride.UpdatedByUserId
        });
      }
      else
      {
        existing.DailyMessageQuota = quotaOverride.DailyMessageQuota;
        existing.MonthlyTokenQuota = quotaOverride.MonthlyTokenQuota;
        existing.ExpiresAtUtc = quotaOverride.ExpiresAtUtc;
        existing.Reason = quotaOverride.Reason;
        existing.UpdatedAtUtc = quotaOverride.UpdatedAtUtc;
        existing.UpdatedByUserId = quotaOverride.UpdatedByUserId;
      }

      await dbContext.SaveChangesAsync(cancellationToken);
      return Result.Success();
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      return Result.Failure(ChatErrors.PersistenceFailure);
    }
  }

  /// <inheritdoc />
  public async Task<Result<bool>> DeleteByUserIdAsync(
    Guid userId,
    CancellationToken cancellationToken = default)
  {
    try
    {
      var deleted = await dbContext.LlmQuotaOverrides
        .Where(e => e.UserId == userId)
        .ExecuteDeleteAsync(cancellationToken);

      return Result.Success(deleted > 0);
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      return Result.Failure<bool>(ChatErrors.PersistenceFailure);
    }
  }

  /// <inheritdoc />
  public async Task<Result<AssistantUserOperationalMetrics>> GetUserOperationalMetricsAsync(
    Guid userId,
    DateTimeOffset dayStartUtc,
    DateTimeOffset monthStartUtc,
    CancellationToken cancellationToken = default)
  {
    try
    {
      var quotaOutcomes = LlmUsageOutcomes.QuotaCountedOutcomes;

      var sessionCount = await dbContext.ChatSessions
        .AsNoTracking()
        .CountAsync(s => s.UserId == userId, cancellationToken);

      var dailyCount = await dbContext.LlmUsageEvents
        .AsNoTracking()
        .CountAsync(
          e => e.UserId == userId
               && quotaOutcomes.Contains(e.Outcome)
               && e.OccurredAtUtc >= dayStartUtc,
          cancellationToken);

      var monthlyTokens = await dbContext.LlmUsageEvents
        .AsNoTracking()
        .Where(e => e.UserId == userId
                    && quotaOutcomes.Contains(e.Outcome)
                    && e.OccurredAtUtc >= monthStartUtc)
        .SumAsync(e => (long?)e.TotalTokens, cancellationToken) ?? 0L;

      var monthlyCost = await dbContext.LlmUsageEvents
        .AsNoTracking()
        .Where(e => e.UserId == userId
                    && e.OccurredAtUtc >= monthStartUtc)
        .SumAsync(e => (decimal?)e.EstimatedCostUsd, cancellationToken) ?? 0m;

      return Result.Success(new AssistantUserOperationalMetrics(
        sessionCount,
        dailyCount,
        monthlyTokens,
        monthlyCost));
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      return Result.Failure<AssistantUserOperationalMetrics>(ChatErrors.PersistenceFailure);
    }
  }
}
