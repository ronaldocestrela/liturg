namespace Liturg.Modules.Backoffice.Api;

/// <summary>
/// Requisição administrativa mutável que exige motivo auditável (ex.: suspensão, reativação ou revogação de sessões).
/// </summary>
/// <param name="Reason">Motivo administrativo obrigatório (até 500 caracteres).</param>
public sealed record AdminActionReasonRequest(string Reason);

/// <summary>
/// Requisição administrativa para alterar o papel operacional de uma conta.
/// </summary>
/// <param name="Role">Novo papel (<c>User</c>, <c>Analyst</c>, <c>Support</c> ou <c>Admin</c>).</param>
/// <param name="Reason">Motivo administrativo obrigatório.</param>
public sealed record AdminChangeRoleRequest(string Role, string Reason);

/// <summary>
/// Requisição administrativa para concessão, ajuste ou revogação manual de assinatura.
/// </summary>
/// <param name="Status">Status desejado (<c>Active</c>, <c>GracePeriod</c>, <c>Canceled</c>, <c>Expired</c> ou <c>Revoked</c>).</param>
/// <param name="PlanCode">Código do plano opcional (padrão <c>manual_courtesy</c>).</param>
/// <param name="CurrentPeriodEndUtc">Data/hora UTC de expiração (obrigatória e futura para status que concedem acesso).</param>
/// <param name="Reason">Motivo administrativo obrigatório.</param>
public sealed record AdminSubscriptionOverrideRequest(
  string Status,
  string? PlanCode,
  DateTimeOffset? CurrentPeriodEndUtc,
  string Reason);

/// <summary>
/// Requisição administrativa para definir ou remover override temporário de cotas diária/mensal de LLM.
/// </summary>
/// <param name="DailyMessageQuota">Cota diária sobrescrita de mensagens (nulo mantém padrão; ambos nulos limpam override).</param>
/// <param name="MonthlyTokenQuota">Cota mensal sobrescrita de tokens (nulo mantém padrão; ambos nulos limpam override).</param>
/// <param name="ExpiresAtUtc">Instante UTC opcional de expiração do override.</param>
/// <param name="Reason">Motivo administrativo obrigatório.</param>
public sealed record AdminLlmQuotaOverrideRequest(
  int? DailyMessageQuota,
  long? MonthlyTokenQuota,
  DateTimeOffset? ExpiresAtUtc,
  string Reason);

/// <summary>
/// Resumo de assinatura retornado em endpoints administrativos.
/// </summary>
public sealed record AdminSubscriptionSummaryContract(
  Guid SubscriptionId,
  bool HasActiveAccess,
  string PlanCode,
  string Status,
  string Provider,
  string ExternalSubscriptionId,
  DateTimeOffset CurrentPeriodEndUtc,
  DateTimeOffset UpdatedAtUtc);

/// <summary>
/// Item de usuário na listagem paginada <c>GET /api/v1/admin/users</c>.
/// </summary>
public sealed record AdminUserListItemContract(
  Guid UserId,
  string Email,
  string DisplayName,
  string Status,
  string Role,
  DateTimeOffset CreatedAtUtc,
  DateTimeOffset? LastLoginAtUtc,
  DateTimeOffset? SuspendedAtUtc,
  string? SuspensionReason,
  AdminSubscriptionSummaryContract? Subscription);

/// <summary>
/// Resposta paginada da listagem de usuários no Backoffice.
/// </summary>
public sealed record AdminUserListPageContract(
  IReadOnlyList<AdminUserListItemContract> Items,
  int Page,
  int PageSize,
  int TotalCount);

/// <summary>
/// Metadados operacionais da conta na visão 360° (sem senha ou conteúdo privado).
/// </summary>
public sealed record AdminUserAccountDetailContract(
  Guid UserId,
  string Email,
  string DisplayName,
  bool HasPassword,
  string Status,
  string Role,
  DateTimeOffset CreatedAtUtc,
  DateTimeOffset? LastLoginAtUtc,
  DateTimeOffset? SuspendedAtUtc,
  string? SuspensionReason,
  IReadOnlyList<string> LinkedProviders,
  int ActiveRefreshTokenCount,
  int FavoritesCount,
  int RosaryCompletionsCount,
  int DevotionalActivitiesCount);

/// <summary>
/// Evento de webhook processado associado à conta na visão 360°.
/// </summary>
public sealed record AdminWebhookEventContract(
  string Provider,
  string ExternalEventId,
  string EventType,
  DateTimeOffset ProcessedAtUtc);

/// <summary>
/// Detalhe de assinatura e webhooks recentes na visão 360°.
/// </summary>
/// <param name="CurrentSubscription">Resumo da assinatura mais recente ou <c>null</c> se inexistente.</param>
/// <param name="RecentWebhooks">Eventos de webhook processados recentemente vinculados ao usuário.</param>
/// <param name="ExternalCustomerId">Identificador externo do cliente de cobrança no gateway (ex.: <c>cus_...</c>), quando vinculado.</param>
public sealed record AdminUserSubscriptionDetailContract(
  AdminSubscriptionSummaryContract? CurrentSubscription,
  IReadOnlyList<AdminWebhookEventContract> RecentWebhooks,
  string? ExternalCustomerId = null);

/// <summary>
/// Override ativo de cota de LLM de um usuário.
/// </summary>
public sealed record AdminActiveQuotaOverrideContract(
  int? DailyMessageQuota,
  long? MonthlyTokenQuota,
  DateTimeOffset? ExpiresAtUtc,
  string Reason,
  DateTimeOffset UpdatedAtUtc,
  Guid UpdatedByUserId);

/// <summary>
/// Métricas de sessões, consumo LLM e cotas efetivas na visão 360° (sem texto de conversas).
/// </summary>
public sealed record AdminUserAssistantQuotaContract(
  Guid UserId,
  int SessionCount,
  int DailyMessageCount,
  long MonthlyTokensUsed,
  decimal MonthlyEstimatedCostUsd,
  int DefaultDailyMessageQuota,
  long DefaultMonthlyTokenQuota,
  int EffectiveDailyMessageQuota,
  long EffectiveMonthlyTokenQuota,
  AdminActiveQuotaOverrideContract? ActiveOverride);

/// <summary>
/// Visão 360° administrativa de um usuário (<c>GET /api/v1/admin/users/{id}</c>).
/// </summary>
public sealed record AdminUser360Contract(
  AdminUserAccountDetailContract Account,
  AdminUserSubscriptionDetailContract Subscription,
  AdminUserAssistantQuotaContract Assistant);

/// <summary>
/// Resposta de suspensão ou reativação administrativa de conta.
/// </summary>
public sealed record AdminUserLifecycleContract(
  Guid UserId,
  string Email,
  string Status,
  DateTimeOffset? SuspendedAtUtc,
  string? SuspensionReason,
  int RevokedClientRefreshTokens);

/// <summary>
/// Resposta de revogação global de sessões de um usuário.
/// </summary>
public sealed record AdminUserSessionsRevokedContract(
  Guid UserId,
  int RevokedClientRefreshTokens,
  int RevokedBackofficeRefreshTokens);

/// <summary>
/// Resposta de alteração administrativa de papel de uma conta.
/// </summary>
public sealed record AdminUserRoleChangedContract(
  Guid UserId,
  string Email,
  string PreviousRole,
  string NewRole);

/// <summary>
/// Registro individual da trilha de auditoria administrativa (<c>GET /api/v1/admin/audit-logs</c>).
/// </summary>
public sealed record AdminAuditLogItemContract(
  Guid Id,
  DateTimeOffset OccurredAtUtc,
  Guid ActorUserId,
  string ActorEmail,
  string Action,
  string TargetType,
  string TargetId,
  string Reason,
  string? MetadataJson,
  string? IpAddress);

/// <summary>
/// Resposta paginada da consulta à trilha de auditoria administrativa.
/// </summary>
public sealed record AdminAuditLogPageContract(
  IReadOnlyList<AdminAuditLogItemContract> Items,
  int Page,
  int PageSize,
  int TotalCount);
