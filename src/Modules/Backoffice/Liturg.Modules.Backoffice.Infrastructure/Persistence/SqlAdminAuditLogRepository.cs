using Liturg.Modules.Backoffice.Domain;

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
}
