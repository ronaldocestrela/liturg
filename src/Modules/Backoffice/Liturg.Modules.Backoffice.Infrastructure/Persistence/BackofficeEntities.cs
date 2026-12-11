namespace Liturg.Modules.Backoffice.Infrastructure.Persistence;

/// <summary>
/// Entidade EF Core imutável para a trilha de auditoria administrativa (<c>backoffice.AdminAuditLogs</c>).
/// </summary>
public sealed class AdminAuditLogEntity
{
  /// <summary>
  /// Identificador único do registro de auditoria.
  /// </summary>
  public Guid Id { get; set; }

  /// <summary>
  /// Instante UTC em que a ação ocorreu.
  /// </summary>
  public DateTimeOffset OccurredAtUtc { get; set; }

  /// <summary>
  /// Identificador do operador (ou <see cref="Guid.Empty"/> para ações sistêmicas).
  /// </summary>
  public Guid ActorUserId { get; set; }

  /// <summary>
  /// E-mail do operador ou identificador sistêmico.
  /// </summary>
  public string ActorEmail { get; set; } = string.Empty;

  /// <summary>
  /// Código semântico da ação executada.
  /// </summary>
  public string Action { get; set; } = string.Empty;

  /// <summary>
  /// Tipo do alvo afetado pela ação.
  /// </summary>
  public string TargetType { get; set; } = string.Empty;

  /// <summary>
  /// Identificador do alvo afetado.
  /// </summary>
  public string TargetId { get; set; } = string.Empty;

  /// <summary>
  /// Motivo administrativo auditável.
  /// </summary>
  public string Reason { get; set; } = string.Empty;

  /// <summary>
  /// Metadados adicionais em JSON (sem conteúdo de conversas).
  /// </summary>
  public string? MetadataJson { get; set; }

  /// <summary>
  /// Endereço IP de origem da requisição administrativa.
  /// </summary>
  public string? IpAddress { get; set; }
}

/// <summary>
/// Entidade EF Core para refresh tokens administrativos segregados (<c>backoffice.BackofficeRefreshTokens</c>).
/// </summary>
public sealed class BackofficeRefreshTokenEntity
{
  /// <summary>
  /// Identificador único do refresh token.
  /// </summary>
  public Guid Id { get; set; }

  /// <summary>
  /// Identificador do operador dono do token.
  /// </summary>
  public Guid UserId { get; set; }

  /// <summary>
  /// Hash SHA-256 em hexadecimal do refresh token.
  /// </summary>
  public string TokenHash { get; set; } = string.Empty;

  /// <summary>
  /// Instante UTC de expiração.
  /// </summary>
  public DateTimeOffset ExpiresAtUtc { get; set; }

  /// <summary>
  /// Indica se o refresh token foi revogado.
  /// </summary>
  public bool Revoked { get; set; }
}
