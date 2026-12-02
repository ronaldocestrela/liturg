using Liturg.Modules.Liturgy.Application;
using Liturg.Modules.Liturgy.Domain;
using Liturg.Modules.Liturgy.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Liturgy.Infrastructure;

/// <summary>
/// Cache de liturgia resolvida por data no SQL Server.
/// </summary>
public sealed class SqlLiturgyDayCache(LiturgyDbContext dbContext) : ILiturgyDayCache
{
  /// <inheritdoc />
  public async Task<DailyLiturgy?> FindAsync(string dateKey, CancellationToken cancellationToken = default)
  {
    var entry = await dbContext.DayCache
      .AsNoTracking()
      .FirstOrDefaultAsync(e => e.DateKey == dateKey, cancellationToken);

    return entry is null ? null : DailyLiturgyCacheSerializer.FromJson(entry.PayloadJson);
  }

  /// <inheritdoc />
  public async Task StoreAsync(string dateKey, DailyLiturgy liturgy, CancellationToken cancellationToken = default)
  {
    var payload = DailyLiturgyCacheSerializer.ToJson(liturgy);
    var existing = await dbContext.DayCache.FirstOrDefaultAsync(e => e.DateKey == dateKey, cancellationToken);

    if (existing is null)
    {
      dbContext.DayCache.Add(new LiturgyDayCacheEntry
      {
        DateKey = dateKey,
        PayloadJson = payload,
        StoredAtUtc = DateTimeOffset.UtcNow
      });
    }
    else
    {
      existing.PayloadJson = payload;
      existing.StoredAtUtc = DateTimeOffset.UtcNow;
    }

    await dbContext.SaveChangesAsync(cancellationToken);
  }
}