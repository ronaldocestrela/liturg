namespace Liturg.Modules.Backoffice.Domain;

/// <summary>
/// Critérios de filtragem e paginação da trilha de auditoria administrativa (ADR-0042 e ADR-0044).
/// </summary>
/// <param name="ActorUserId">Filtro opcional pelo identificador do operador.</param>
/// <param name="ActorEmail">Filtro opcional por trecho do e-mail do operador.</param>
/// <param name="Action">Filtro opcional pelo código da ação (ex.: <c>user.suspend</c>).</param>
/// <param name="TargetType">Filtro opcional pelo tipo do alvo (ex.: <c>User</c>).</param>
/// <param name="TargetId">Filtro opcional pelo identificador do alvo.</param>
/// <param name="FromUtc">Instante UTC inicial da ocorrência.</param>
/// <param name="ToUtc">Instante UTC final da ocorrência.</param>
/// <param name="Page">Página solicitada (base 1).</param>
/// <param name="PageSize">Quantidade de registros por página.</param>
public sealed record AdminAuditLogQueryFilter(
  Guid? ActorUserId,
  string? ActorEmail,
  string? Action,
  string? TargetType,
  string? TargetId,
  DateTimeOffset? FromUtc,
  DateTimeOffset? ToUtc,
  int Page,
  int PageSize);

/// <summary>
/// Resultado paginado de consulta à trilha de auditoria administrativa.
/// </summary>
/// <param name="Items">Entradas de auditoria da página atual ordenadas da mais recente para a mais antiga.</param>
/// <param name="TotalCount">Total geral de entradas que atendem aos filtros.</param>
public sealed record AdminAuditLogPage(
  IReadOnlyList<AdminAuditLog> Items,
  int TotalCount);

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

  /// <summary>
  /// Consulta de forma paginada e filtrada os registros da trilha de auditoria administrativa.
  /// </summary>
  /// <param name="filter">Critérios de filtro e paginação.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Página de registros ordenados por <see cref="AdminAuditLog.OccurredAtUtc"/> decrescente.</returns>
  Task<AdminAuditLogPage> QueryAsync(
    AdminAuditLogQueryFilter filter,
    CancellationToken cancellationToken);
}
