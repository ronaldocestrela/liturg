namespace Liturg.Modules.Backoffice.Application;

/// <summary>
/// Perfil resumido do operador administrativo autenticado no Backoffice.
/// </summary>
/// <param name="UserId">Identificador único da conta.</param>
/// <param name="Email">E-mail do operador.</param>
/// <param name="DisplayName">Nome de exibição.</param>
/// <param name="Role">Papel administrativo (<c>Analyst</c>, <c>Support</c> ou <c>Admin</c>).</param>
public sealed record BackofficeOperatorProfile(
  Guid UserId,
  string Email,
  string DisplayName,
  string Role);

/// <summary>
/// Resposta de sessão administrativa contendo tokens segregados e perfil do operador.
/// </summary>
/// <param name="AccessToken">JWT com audiência <c>liturg-backoffice</c>.</param>
/// <param name="RefreshToken">Refresh token opaco exclusivo do Backoffice.</param>
/// <param name="ExpiresInSeconds">Tempo de vida do access token em segundos.</param>
/// <param name="Operator">Perfil do operador autenticado.</param>
public sealed record BackofficeSessionResponse(
  string AccessToken,
  string RefreshToken,
  int ExpiresInSeconds,
  BackofficeOperatorProfile Operator);

/// <summary>
/// Dados necessários para registrar uma ação administrativa mutável na trilha de auditoria.
/// </summary>
/// <param name="ActorUserId">Identificador do operador.</param>
/// <param name="ActorEmail">E-mail do operador.</param>
/// <param name="Action">Código semântico da ação.</param>
/// <param name="TargetType">Tipo do alvo afetado.</param>
/// <param name="TargetId">Identificador do alvo afetado.</param>
/// <param name="Reason">Motivo administrativo obrigatório.</param>
/// <param name="MetadataJson">Metadados JSON opcionais sem dados sensíveis.</param>
/// <param name="IpAddress">IP de origem da requisição.</param>
public sealed record AdminAuditContext(
  Guid ActorUserId,
  string ActorEmail,
  string Action,
  string TargetType,
  string TargetId,
  string? Reason,
  string? MetadataJson = null,
  string? IpAddress = null);
