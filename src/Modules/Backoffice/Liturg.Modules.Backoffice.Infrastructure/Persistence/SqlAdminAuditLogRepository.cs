using Liturg.Modules.Backoffice.Domain;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Backoffice.Infrastructure.Persistence;

/// <summary>
/// Implementação SQL Server (EF Core) append-only de <see cref="IAdminAuditLogRepository"/>.
/// </summary>
public sealed class SqlAdminAuditLogRepository(BackofficeDbContext db) : IAdminAuditLogRepository
{
  /// <inheritdoc />
  public async Task AddAsync(AdminAuditLog entry, CancellationToken cancellationToken)
  {
    db.AdminAuditLogs.Add(
      new AdminAuditLogEntity
      {
        Id = entry.Id,
        OccurredAtUtc = entry.OccurredAtUtc,
        ActorUserId = entry.ActorUserId,
        ActorEmail = entry.ActorEmail,
        Action = entry.Action,
        TargetType = entry.TargetType,
        TargetId = entry.TargetId,
        Reason = entry.Reason,
        MetadataJson = entry.MetadataJson,
        IpAddress = entry.IpAddress
      });

    await db.SaveChangesAsync(cancellationToken);
  }

  /// <inheritdoc />
  public async Task<AdminAuditLogPage> QueryAsync(
    AdminAuditLogQueryFilter filter,
    CancellationToken cancellationToken)
  {
    var query = db.AdminAuditLogs.AsNoTracking().AsQueryable();

    if (filter.ActorUserId.HasValue && filter.ActorUserId.Value != Guid.Empty)
    {
      var actorId = filter.ActorUserId.Value;
      query = query.Where(e => e.ActorUserId == actorId);
    }

    if (!string.IsNullOrWhiteSpace(filter.ActorEmail))
    {
      var actorEmail = filter.ActorEmail.Trim();
      query = query.Where(e => e.ActorEmail.Contains(actorEmail));
    }

    if (!string.IsNullOrWhiteSpace(filter.Action))
    {
      var action = filter.Action.Trim();
      query = query.Where(e => e.Action == action);
    }

    if (!string.IsNullOrWhiteSpace(filter.TargetType))
    {
      var targetType = filter.TargetType.Trim();
      query = query.Where(e => e.TargetType == targetType);
    }

    if (!string.IsNullOrWhiteSpace(filter.TargetId))
    {
      var targetId = filter.TargetId.Trim();
      query = query.Where(e => e.TargetId == targetId);
    }

    if (filter.FromUtc.HasValue)
    {
      var from = filter.FromUtc.Value;
      query = query.Where(e => e.OccurredAtUtc >= from);
    }

    if (filter.ToUtc.HasValue)
    {
      var to = filter.ToUtc.Value;
      query = query.Where(e => e.OccurredAtUtc <= to);
    }

    var totalCount = await query.CountAsync(cancellationToken);
    if (totalCount == 0)
    {
      return new AdminAuditLogPage([], 0);
    }

    var skip = (filter.Page - 1) * filter.PageSize;
    var rows = await query
      .OrderByDescending(e => e.OccurredAtUtc)
      .ThenByDescending(e => e.Id)
      .Skip(skip)
      .Take(filter.PageSize)
      .ToListAsync(cancellationToken);

    var items = rows
      .Select(e => new AdminAuditLog(
        e.Id,
        e.OccurredAtUtc,
        e.ActorUserId,
        e.ActorEmail,
        e.Action,
        e.TargetType,
        e.TargetId,
        e.Reason,
        e.MetadataJson,
        e.IpAddress))
      .ToList();

    return new AdminAuditLogPage(items, totalCount);
  }
}
