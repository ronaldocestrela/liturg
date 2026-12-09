using Liturg.SharedKernel;

namespace Liturg.Modules.Backoffice.Domain;

/// <summary>
/// Registro imutável (append-only) da trilha de auditoria administrativa em <c>backoffice.AdminAuditLogs</c> (ADR-0042).
/// </summary>
/// <param name="Id">Identificador único do evento de auditoria.</param>
/// <param name="OccurredAtUtc">Instante UTC em que a ação ocorreu.</param>
/// <param name="ActorUserId">Identificador do operador administrativo (ou <see cref="Guid.Empty"/> para ações de sistema/bootstrap).</param>
/// <param name="ActorEmail">E-mail do operador ou identificador sistêmico (<c>system</c>).</param>
/// <param name="Action">Código semântico da ação executada (ex.: <c>auth.login.succeeded</c>, <c>user.suspend</c>).</param>
/// <param name="TargetType">Tipo do alvo afetado (ex.: <c>User</c>, <c>Session</c>, <c>System</c>).</param>
/// <param name="TargetId">Identificador do alvo afetado.</param>
/// <param name="Reason">Motivo administrativo obrigatório e auditável da ação.</param>
/// <param name="MetadataJson">Metadados complementares em JSON sem conteúdo sensível ou texto de conversas.</param>
/// <param name="IpAddress">Endereço IP de origem da requisição administrativa, quando disponível.</param>
public sealed record AdminAuditLog(
  Guid Id,
  DateTimeOffset OccurredAtUtc,
  Guid ActorUserId,
  string ActorEmail,
  string Action,
  string TargetType,
  string TargetId,
  string Reason,
  string? MetadataJson = null,
  string? IpAddress = null)
{
  /// <summary>
  /// Limite máximo de caracteres permitido para <see cref="Reason"/>.
  /// </summary>
  public const int MaxReasonLength = 500;

  /// <summary>
  /// Limite máximo de caracteres permitido para <see cref="Action"/>.
  /// </summary>
  public const int MaxActionLength = 120;

  /// <summary>
  /// Limite máximo de caracteres permitido para <see cref="TargetType"/>.
  /// </summary>
  public const int MaxTargetTypeLength = 64;

  /// <summary>
  /// Limite máximo de caracteres permitido para <see cref="TargetId"/>.
  /// </summary>
  public const int MaxTargetIdLength = 128;

  /// <summary>
  /// Limite máximo de caracteres permitido para <see cref="ActorEmail"/>.
  /// </summary>
  public const int MaxActorEmailLength = 320;

  /// <summary>
  /// Limite máximo de caracteres permitido para <see cref="IpAddress"/>.
  /// </summary>
  public const int MaxIpAddressLength = 64;

  /// <summary>
  /// Cria e valida uma nova entrada imutável de auditoria administrativa.
  /// </summary>
  /// <param name="occurredAtUtc">Instante UTC da ocorrência.</param>
  /// <param name="actorUserId">Identificador do operador.</param>
  /// <param name="actorEmail">E-mail do operador ou identificador sistêmico.</param>
  /// <param name="action">Código da ação executada.</param>
  /// <param name="targetType">Tipo do alvo afetado.</param>
  /// <param name="targetId">Identificador do alvo afetado.</param>
  /// <param name="reason">Motivo administrativo obrigatório.</param>
  /// <param name="metadataJson">Metadados JSON opcionais.</param>
  /// <param name="ipAddress">IP de origem opcional.</param>
  /// <param name="id">Identificador opcional (gera novo <see cref="Guid"/> se omitido).</param>
  /// <returns><see cref="Result{T}"/> com a entrada válida ou falha de validação.</returns>
  public static Result<AdminAuditLog> Create(
    DateTimeOffset occurredAtUtc,
    Guid actorUserId,
    string? actorEmail,
    string? action,
    string? targetType,
    string? targetId,
    string? reason,
    string? metadataJson = null,
    string? ipAddress = null,
    Guid? id = null)
  {
    if (string.IsNullOrWhiteSpace(actorEmail))
    {
      return Result.Failure<AdminAuditLog>(BackofficeErrors.AuditActorEmailRequired);
    }

    if (string.IsNullOrWhiteSpace(action))
    {
      return Result.Failure<AdminAuditLog>(BackofficeErrors.AuditActionRequired);
    }

    if (string.IsNullOrWhiteSpace(targetType) || string.IsNullOrWhiteSpace(targetId))
    {
      return Result.Failure<AdminAuditLog>(BackofficeErrors.AuditTargetRequired);
    }

    if (string.IsNullOrWhiteSpace(reason))
    {
      return Result.Failure<AdminAuditLog>(BackofficeErrors.AuditReasonRequired);
    }

    var trimmedReason = reason.Trim();
    if (trimmedReason.Length > MaxReasonLength)
    {
      return Result.Failure<AdminAuditLog>(BackofficeErrors.AuditReasonTooLong);
    }

    var trimmedEmail = Truncate(actorEmail.Trim(), MaxActorEmailLength);
    var trimmedAction = Truncate(action.Trim(), MaxActionLength);
    var trimmedTargetType = Truncate(targetType.Trim(), MaxTargetTypeLength);
    var trimmedTargetId = Truncate(targetId.Trim(), MaxTargetIdLength);
    var trimmedIp = string.IsNullOrWhiteSpace(ipAddress)
      ? null
      : Truncate(ipAddress.Trim(), MaxIpAddressLength);

    return Result.Success(
      new AdminAuditLog(
        id is { } explicitId && explicitId != Guid.Empty ? explicitId : Guid.NewGuid(),
        occurredAtUtc,
        actorUserId,
        trimmedEmail,
        trimmedAction,
        trimmedTargetType,
        trimmedTargetId,
        trimmedReason,
        string.IsNullOrWhiteSpace(metadataJson) ? null : metadataJson.Trim(),
        trimmedIp));
  }

  private static string Truncate(string value, int maxLength) =>
    value.Length <= maxLength ? value : value[..maxLength];
}
