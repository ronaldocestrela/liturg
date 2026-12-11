namespace Liturg.Backoffice.Services;

/// <summary>
/// Regras puras de autorização visual (RBAC) do Backoffice, espelhando as políticas do backend (ADR-0042 e ADR-0044).
/// </summary>
public static class BackofficePermissions
{
  /// <summary>Papel somente leitura (consultas e dashboards).</summary>
  public const string RoleAnalyst = "Analyst";

  /// <summary>Papel de suporte operacional.</summary>
  public const string RoleSupport = "Support";

  /// <summary>Papel de administração plena.</summary>
  public const string RoleAdmin = "Admin";

  /// <summary>
  /// Verifica se o papel possui permissão de leitura no Backoffice.
  /// </summary>
  public static bool CanRead(string? role) =>
    IsRole(role, RoleAnalyst) || IsRole(role, RoleSupport) || IsRole(role, RoleAdmin);

  /// <summary>
  /// Verifica se o papel pode executar ações de suporte (suspender/reativar, revogar sessões, override de cota LLM).
  /// </summary>
  public static bool CanPerformSupportActions(string? role) =>
    IsRole(role, RoleSupport) || IsRole(role, RoleAdmin);

  /// <summary>
  /// Verifica se o papel pode executar ações exclusivas de administrador (assinatura manual e alteração de papéis).
  /// </summary>
  public static bool CanPerformAdminActions(string? role) =>
    IsRole(role, RoleAdmin);

  /// <summary>
  /// Indica se o operador atua em modo estritamente somente leitura (<c>Analyst</c>).
  /// </summary>
  public static bool IsReadOnly(string? role) =>
    IsRole(role, RoleAnalyst);

  /// <summary>
  /// Verifica se o operador pode suspender a conta alvo (exige <c>Support</c>/<c>Admin</c> e impede auto-suspensão).
  /// </summary>
  public static bool CanSuspendUser(string? actorRole, Guid actorUserId, Guid targetUserId, string? targetStatus) =>
    CanPerformSupportActions(actorRole)
    && actorUserId != targetUserId
    && string.Equals(targetStatus, "Active", StringComparison.OrdinalIgnoreCase);

  /// <summary>
  /// Verifica se o operador pode reativar a conta alvo.
  /// </summary>
  public static bool CanReactivateUser(string? actorRole, string? targetStatus) =>
    CanPerformSupportActions(actorRole)
    && string.Equals(targetStatus, "Suspended", StringComparison.OrdinalIgnoreCase);

  /// <summary>
  /// Verifica se o operador pode alterar o papel da conta alvo (exige <c>Admin</c> e impede auto-alteração).
  /// </summary>
  public static bool CanChangeUserRole(string? actorRole, Guid actorUserId, Guid targetUserId) =>
    CanPerformAdminActions(actorRole) && actorUserId != targetUserId;

  /// <summary>
  /// Verifica se o operador pode disparar reconciliação direta com a Stripe (exige <c>Support</c>/<c>Admin</c> e assinatura Stripe).
  /// </summary>
  public static bool CanReconcileSubscription(string? actorRole, string? provider) =>
    CanPerformSupportActions(actorRole)
    && string.Equals(provider, "Stripe", StringComparison.OrdinalIgnoreCase);

  /// <summary>
  /// Valida se o motivo administrativo obrigatório está preenchido e respeita o limite de 500 caracteres.
  /// </summary>
  public static bool IsValidReason(string? reason)
  {
    if (string.IsNullOrWhiteSpace(reason))
    {
      return false;
    }

    return reason.Trim().Length <= 500;
  }

  private static bool IsRole(string? role, string expected) =>
    string.Equals(role, expected, StringComparison.OrdinalIgnoreCase);
}
