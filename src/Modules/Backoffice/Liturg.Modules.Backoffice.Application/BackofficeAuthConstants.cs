namespace Liturg.Modules.Backoffice.Application;

/// <summary>
/// Constantes de autenticação, autorização (RBAC), CORS e rate limiting do Backoffice (ADR-0042).
/// </summary>
public static class BackofficeAuthConstants
{
  /// <summary>
  /// Nome do esquema JwtBearer dedicado às rotas administrativas.
  /// </summary>
  public const string AuthenticationScheme = "BackofficeBearer";

  /// <summary>
  /// Emissor esperado nos tokens JWT do Backoffice.
  /// </summary>
  public const string Issuer = "liturg";

  /// <summary>
  /// Audiência exclusiva dos tokens JWT do Backoffice.
  /// </summary>
  public const string Audience = "liturg-backoffice";

  /// <summary>
  /// Política RBAC para leitura de usuários, dashboards LLM e auditoria (<c>Analyst</c>, <c>Support</c>, <c>Admin</c>).
  /// </summary>
  public const string PolicyRead = "BackofficeRead";

  /// <summary>
  /// Política RBAC para ações operacionais de suporte (<c>Support</c>, <c>Admin</c>).
  /// </summary>
  public const string PolicySupport = "BackofficeSupport";

  /// <summary>
  /// Política RBAC para ações administrativas plenas (<c>Admin</c>).
  /// </summary>
  public const string PolicyAdmin = "BackofficeAdmin";

  /// <summary>
  /// Nome da política CORS dedicada ao frontend separado do Backoffice.
  /// </summary>
  public const string CorsPolicyName = "LiturgBackoffice";

  /// <summary>
  /// Nome da política de rate limiting dedicada às rotas autenticadas do Backoffice.
  /// </summary>
  public const string RateLimitPolicyName = "backoffice";

  /// <summary>
  /// Nome da política de rate limiting mais restritiva para autenticação administrativa.
  /// </summary>
  public const string AuthRateLimitPolicyName = "backoffice_auth";

  /// <summary>
  /// Papéis permitidos na política <see cref="PolicyRead"/>.
  /// </summary>
  public static readonly string[] ReadRoles = ["Analyst", "Support", "Admin"];

  /// <summary>
  /// Papéis permitidos na política <see cref="PolicySupport"/>.
  /// </summary>
  public static readonly string[] SupportRoles = ["Support", "Admin"];

  /// <summary>
  /// Papéis permitidos na política <see cref="PolicyAdmin"/>.
  /// </summary>
  public static readonly string[] AdminRoles = ["Admin"];
}
