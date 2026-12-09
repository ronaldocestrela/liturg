using Liturg.Modules.Backoffice.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Backoffice.Application.Audit;

/// <summary>
/// Parâmetros de consulta paginada e filtrada da trilha de auditoria administrativa.
/// </summary>
/// <param name="ActorUserId">Filtro opcional por identificador do operador.</param>
/// <param name="ActorEmail">Filtro opcional por trecho do e-mail do operador.</param>
/// <param name="Action">Filtro opcional por código da ação.</param>
/// <param name="TargetType">Filtro opcional por tipo do alvo.</param>
/// <param name="TargetId">Filtro opcional por identificador do alvo.</param>
/// <param name="FromUtc">Instante UTC inicial.</param>
/// <param name="ToUtc">Instante UTC final.</param>
/// <param name="Page">Página solicitada (base 1).</param>
/// <param name="PageSize">Quantidade de registros por página (1 a 100).</param>
public sealed record ListAdminAuditLogsFilter(
  Guid? ActorUserId = null,
  string? ActorEmail = null,
  string? Action = null,
  string? TargetType = null,
  string? TargetId = null,
  DateTimeOffset? FromUtc = null,
  DateTimeOffset? ToUtc = null,
  int Page = 1,
  int PageSize = 20);

/// <summary>
/// Resultado paginado de consulta à trilha de auditoria administrativa.
/// </summary>
/// <param name="Items">Registros de auditoria da página atual.</param>
/// <param name="Page">Página retornada (base 1).</param>
/// <param name="PageSize">Tamanho de página aplicado.</param>
/// <param name="TotalCount">Total geral de registros que atendem aos filtros.</param>
public sealed record ListAdminAuditLogsPage(
  IReadOnlyList<AdminAuditLog> Items,
  int Page,
  int PageSize,
  int TotalCount);

/// <summary>
/// Caso de uso para consulta paginada e filtrável da trilha de auditoria em <c>backoffice.AdminAuditLogs</c> (ADR-0042 e ADR-0044).
/// </summary>
public sealed class ListAdminAuditLogsQuery(IAdminAuditLogRepository auditLogRepository)
{
  private const int MaxPageSize = 100;

  /// <summary>
  /// Valida os parâmetros de filtro e retorna uma página de registros de auditoria ordenados do mais recente ao mais antigo.
  /// </summary>
  public async Task<Result<ListAdminAuditLogsPage>> ExecuteAsync(
    ListAdminAuditLogsFilter filter,
    CancellationToken cancellationToken)
  {
    ArgumentNullException.ThrowIfNull(filter);

    if (filter.Page < 1 || filter.PageSize < 1 || filter.PageSize > MaxPageSize)
    {
      return Result.Failure<ListAdminAuditLogsPage>(BackofficeErrors.InvalidQueryFilter);
    }

    if (filter.FromUtc.HasValue && filter.ToUtc.HasValue && filter.FromUtc.Value > filter.ToUtc.Value)
    {
      return Result.Failure<ListAdminAuditLogsPage>(BackofficeErrors.InvalidQueryFilter);
    }

    var page = await auditLogRepository.QueryAsync(
      new AdminAuditLogQueryFilter(
        filter.ActorUserId,
        filter.ActorEmail,
        filter.Action,
        filter.TargetType,
        filter.TargetId,
        filter.FromUtc?.ToUniversalTime(),
        filter.ToUtc?.ToUniversalTime(),
        filter.Page,
        filter.PageSize),
      cancellationToken);

    return Result.Success(new ListAdminAuditLogsPage(page.Items, filter.Page, filter.PageSize, page.TotalCount));
  }
}
