using Liturg.SharedKernel;

namespace Liturg.Modules.Subscriptions.Application.Contracts;

/// <summary>
/// Resumo de assinatura de um usuário exposto ao Backoffice via contrato de Application (ADR-0041 e ADR-0044).
/// </summary>
/// <param name="SubscriptionId">Identificador da assinatura.</param>
/// <param name="UserId">Identificador do usuário.</param>
/// <param name="HasActiveAccess">Indica se o entitlement está ativo no instante da consulta.</param>
/// <param name="PlanCode">Código do plano.</param>
/// <param name="Status">Status da assinatura (<c>Active</c>, <c>GracePeriod</c>, <c>Canceled</c>, <c>Expired</c>, <c>Revoked</c>).</param>
/// <param name="Provider">Provedor da assinatura (<c>Stripe</c>, <c>GooglePlay</c>, <c>AppleAppStore</c>, <c>Manual</c>).</param>
/// <param name="ExternalSubscriptionId">Identificador externo ou manual da assinatura.</param>
/// <param name="CurrentPeriodEndUtc">Fim do ciclo pago atual em UTC.</param>
/// <param name="UpdatedAtUtc">Instante UTC da última atualização.</param>
public sealed record SubscriptionAdminSummary(
  Guid SubscriptionId,
  Guid UserId,
  bool HasActiveAccess,
  string PlanCode,
  string Status,
  string Provider,
  string ExternalSubscriptionId,
  DateTimeOffset CurrentPeriodEndUtc,
  DateTimeOffset UpdatedAtUtc);

/// <summary>
/// Registro de evento de webhook processado associado à conta do usuário.
/// </summary>
/// <param name="Provider">Provedor de origem.</param>
/// <param name="ExternalEventId">Identificador do evento.</param>
/// <param name="EventType">Tipo textual do evento.</param>
/// <param name="ProcessedAtUtc">Instante UTC do processamento.</param>
public sealed record SubscriptionAdminWebhookEvent(
  string Provider,
  string ExternalEventId,
  string EventType,
  DateTimeOffset ProcessedAtUtc);

/// <summary>
/// Visão detalhada da assinatura e histórico de webhooks de um usuário para o Backoffice.
/// </summary>
/// <param name="CurrentSubscription">Assinatura mais recente do usuário, ou <c>null</c> se inexistente.</param>
/// <param name="RecentWebhooks">Eventos de webhook processados recentemente vinculados ao usuário.</param>
/// <param name="ExternalCustomerId">Identificador externo do cliente de cobrança no gateway (ex.: <c>cus_...</c>), quando vinculado.</param>
public sealed record SubscriptionAdminDetail(
  SubscriptionAdminSummary? CurrentSubscription,
  IReadOnlyList<SubscriptionAdminWebhookEvent> RecentWebhooks,
  string? ExternalCustomerId = null);

/// <summary>
/// Resultado da filtragem cross-módulo de usuários por status/provedor de assinatura.
/// </summary>
/// <param name="IsExcludeFilter">Quando <c>true</c>, <see cref="UserIds"/> representa usuários a excluir (ex.: filtro <c>subscriptionStatus=none</c>).</param>
/// <param name="UserIds">Lista de identificadores a incluir ou excluir na consulta de contas.</param>
public sealed record SubscriptionUserFilterMatch(
  bool IsExcludeFilter,
  IReadOnlyCollection<Guid> UserIds);

/// <summary>
/// Comando administrativo para conceder, ajustar ou revogar manualmente o acesso de assinatura de um usuário (ADR-0044).
/// </summary>
/// <param name="Status">Status desejado (<c>Active</c>, <c>GracePeriod</c>, <c>Canceled</c>, <c>Expired</c> ou <c>Revoked</c>).</param>
/// <param name="PlanCode">Código do plano opcional (padrão <c>manual_courtesy</c> quando omitido).</param>
/// <param name="CurrentPeriodEndUtc">Término da vigência em UTC (obrigatório e futuro para status que concedem acesso).</param>
public sealed record ManualSubscriptionOverrideRequest(
  string Status,
  string? PlanCode,
  DateTimeOffset? CurrentPeriodEndUtc);

/// <summary>
/// Contrato público da camada Application do módulo Subscriptions para consultas e overrides administrativos pelo Backoffice (ADR-0041 e ADR-0044).
/// </summary>
public interface ISubscriptionAdminService
{
  /// <summary>
  /// Obtém em lote o resumo da assinatura mais recente para o conjunto de usuários informado.
  /// </summary>
  Task<Result<IReadOnlyDictionary<Guid, SubscriptionAdminSummary>>> GetLatestByUserIdsAsync(
    IReadOnlyCollection<Guid> userIds,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Resolve o conjunto de usuários que atendem aos filtros de status e/ou provedor de assinatura.
  /// </summary>
  Task<Result<SubscriptionUserFilterMatch>> FindUserIdsByFilterAsync(
    string? subscriptionStatus,
    string? provider,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Consulta a assinatura atual e os webhooks recentes processados para um usuário.
  /// </summary>
  Task<Result<SubscriptionAdminDetail>> GetUserSubscriptionDetailAsync(
    Guid userId,
    int webhookLimit = 20,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Aplica concessão, ajuste ou revogação manual auditada de assinatura para um usuário.
  /// </summary>
  Task<Result<SubscriptionAdminSummary>> ApplyManualOverrideAsync(
    Guid userId,
    ManualSubscriptionOverrideRequest request,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Reconcilia o estado da assinatura mais recente do usuário consultando diretamente a API do provedor externo (ex.: Stripe).
  /// </summary>
  Task<Result<SubscriptionAdminSummary>> ReconcileSubscriptionAsync(
    Guid userId,
    CancellationToken cancellationToken = default);
}
