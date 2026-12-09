namespace Liturg.Modules.Backoffice.Domain;

/// <summary>
/// Repositório append-only da trilha de auditoria administrativa em <c>backoffice.AdminAuditLogs</c> (ADR-0042).
/// </summary>
public interface IAdminAuditLogRepository
{
  /// <summary>
  /// Persiste uma nova entrada imutável na trilha de auditoria administrativa.
  /// </summary>
  /// <param name="entry">Registro validado de auditoria.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  Task AddAsync(AdminAuditLog entry, CancellationToken cancellationToken);
}
