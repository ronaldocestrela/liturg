using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Audio.Domain.Contracts;
using Liturg.Modules.Audio.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Audio.Infrastructure.Persistence;

/// <summary>
/// Implementação SQL Server do ledger append-only <see cref="ITtsUsageLedgerRepository"/> no schema <c>audio</c>.
/// </summary>
public sealed class SqlTtsUsageLedgerRepository(AudioDbContext dbContext) : ITtsUsageLedgerRepository
{
  /// <inheritdoc />
  public async Task RecordAsync(TtsUsageEvent usageEvent, CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(usageEvent);
    await dbContext.TtsUsageEvents.AddAsync(usageEvent, cancellationToken);
    await dbContext.SaveChangesAsync(cancellationToken);
  }

  /// <inheritdoc />
  public async Task<int> CountUserOnDemandGenerationsAsync(
    Guid userId,
    DateTimeOffset sinceUtc,
    CancellationToken cancellationToken = default)
  {
    return await dbContext.TtsUsageEvents
      .AsNoTracking()
      .CountAsync(
        x => x.UserId == userId
          && x.TriggerSource == TtsTriggerSource.OnDemand
          && !x.CacheHit
          && x.CreatedAtUtc >= sinceUtc,
        cancellationToken);
  }

  /// <inheritdoc />
  public async Task<long> SumSynthesizedCharactersAsync(
    DateTimeOffset fromUtc,
    DateTimeOffset toUtcExclusive,
    CancellationToken cancellationToken = default)
  {
    return await dbContext.TtsUsageEvents
      .AsNoTracking()
      .Where(x => !x.CacheHit && x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc < toUtcExclusive)
      .SumAsync(x => (long?)x.CharacterCount, cancellationToken) ?? 0L;
  }

  /// <inheritdoc />
  public async Task<TtsUsagePeriodSummary> GetPeriodSummaryAsync(
    DateTimeOffset fromUtc,
    DateTimeOffset toUtcExclusive,
    CancellationToken cancellationToken = default)
  {
    var periodQuery = dbContext.TtsUsageEvents
      .AsNoTracking()
      .Where(x => x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc < toUtcExclusive);

    var grouped = await periodQuery
      .GroupBy(x => x.CacheHit)
      .Select(g => new
      {
        CacheHit = g.Key,
        Count = g.LongCount(),
        Characters = g.Sum(x => (long)x.CharacterCount),
        CostUsd = g.Sum(x => x.EstimatedCostUsd)
      })
      .ToListAsync(cancellationToken);

    var hits = grouped.FirstOrDefault(x => x.CacheHit)?.Count ?? 0L;
    var missesGroup = grouped.FirstOrDefault(x => !x.CacheHit);
    var misses = missesGroup?.Count ?? 0L;
    var characters = missesGroup?.Characters ?? 0L;
    var costUsd = missesGroup?.CostUsd ?? 0m;

    var lastDailyPrewarm = await dbContext.TtsUsageEvents
      .AsNoTracking()
      .Where(x => x.TriggerSource == TtsTriggerSource.DailyJob)
      .OrderByDescending(x => x.CreatedAtUtc)
      .Select(x => (DateTimeOffset?)x.CreatedAtUtc)
      .FirstOrDefaultAsync(cancellationToken);

    return new TtsUsagePeriodSummary(
      TotalRequests: hits + misses,
      CacheHits: hits,
      CacheMisses: misses,
      SynthesizedCharacters: characters,
      EstimatedCostUsd: costUsd,
      LastDailyPrewarmAtUtc: lastDailyPrewarm);
  }
}
