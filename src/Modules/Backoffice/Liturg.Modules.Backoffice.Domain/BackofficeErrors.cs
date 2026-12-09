using Liturg.SharedKernel;

namespace Liturg.Modules.Backoffice.Domain;

/// <summary>
/// Catálogo de erros previsíveis do domínio de Backoffice (ADR-0042).
/// </summary>
public static class BackofficeErrors
{
  /// <summary>
  /// Credenciais administrativas inválidas.
  /// </summary>
  public static readonly Error InvalidCredentials =
    new("backoffice.invalid_credentials", "E-mail ou senha incorretos.", ErrorType.Unauthorized);

  /// <summary>
  /// Conta sem papel administrativo suficiente para acessar o Backoffice.
  /// </summary>
  public static readonly Error InsufficientRole =
    new("backoffice.role_required", "Esta conta não possui permissão administrativa.", ErrorType.Forbidden);

  /// <summary>
  /// Operador administrativo com conta suspensa.
  /// </summary>
  public static readonly Error OperatorSuspended =
    new("account.suspended", "Esta conta está suspensa. Entre em contato com o suporte.", ErrorType.Forbidden);

  /// <summary>
  /// Refresh token administrativo ausente, expirado ou revogado.
  /// </summary>
  public static readonly Error InvalidRefreshToken =
    new("backoffice.invalid_refresh", "Sessão administrativa expirada. Entre novamente.", ErrorType.Unauthorized);

  /// <summary>
  /// Motivo obrigatório da ação administrativa não informado.
  /// </summary>
  public static readonly Error AuditReasonRequired =
    new("backoffice.audit_reason_required", "Informe o motivo da ação administrativa.", ErrorType.Validation);

  /// <summary>
  /// Motivo da ação administrativa excede o limite de caracteres.
  /// </summary>
  public static readonly Error AuditReasonTooLong =
    new("backoffice.audit_reason_too_long", "O motivo da ação administrativa excede 500 caracteres.", ErrorType.Validation);

  /// <summary>
  /// Nome da ação auditada não informado ou inválido.
  /// </summary>
  public static readonly Error AuditActionRequired =
    new("backoffice.audit_action_required", "A ação auditada é obrigatória.", ErrorType.Validation);

  /// <summary>
  /// Alvo da ação auditada não informado ou inválido.
  /// </summary>
  public static readonly Error AuditTargetRequired =
    new("backoffice.audit_target_required", "O tipo e o identificador do alvo são obrigatórios para auditoria.", ErrorType.Validation);

  /// <summary>
  /// E-mail do ator administrativo não informado.
  /// </summary>
  public static readonly Error AuditActorEmailRequired =
    new("backoffice.audit_actor_email_required", "O e-mail do ator administrativo é obrigatório para auditoria.", ErrorType.Validation);

  /// <summary>
  /// Tentativa de um operador suspender ou alterar o papel da própria conta.
  /// </summary>
  public static readonly Error CannotModifyOwnAccount =
    new("backoffice.cannot_modify_self", "Um operador não pode suspender nem alterar o papel da própria conta.", ErrorType.Conflict);

  /// <summary>
  /// Parâmetros de paginação ou filtro de consulta inválidos.
  /// </summary>
  public static readonly Error InvalidQueryFilter =
    new("backoffice.invalid_query_filter", "Os parâmetros de filtro ou paginação informados são inválidos.", ErrorType.Validation);
}
