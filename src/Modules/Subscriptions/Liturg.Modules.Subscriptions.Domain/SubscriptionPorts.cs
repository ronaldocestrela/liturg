using Liturg.SharedKernel;

namespace Liturg.Modules.Subscriptions.Domain;

/// <summary>
/// Resultado da aplicação transacional de um evento de webhook de assinatura.
/// </summary>
public enum WebhookApplyStatus
{
  /// <summary>
  /// Evento inédito processado e persistido com sucesso.
  /// </summary>
  Processed = 1,

  /// <summary>
  /// Evento já havia sido processado anteriormente e foi ignorado de forma idempotente.
  /// </summary>
  Duplicate = 2
}

/// <summary>
/// Contrato de persistência do agregado <see cref="Subscription"/> e do controle de idempotência de webhooks.
/// </summary>
public interface ISubscriptionRepository
{
  /// <summary>
  /// Obtém a assinatura mais recentemente atualizada de um usuário, se existir.
  /// </summary>
  Task<Subscription?> GetLatestByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);

  /// <summary>
  /// Localiza uma assinatura pelo par provedor e identificador externo.
  /// </summary>
  Task<Subscription?> GetByExternalIdAsync(
    SubscriptionProvider provider,
    ExternalSubscriptionId externalSubscriptionId,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Insere ou atualiza a assinatura no armazenamento persistente.
  /// </summary>
  Task<Result> UpsertAsync(Subscription subscription, CancellationToken cancellationToken = default);

  /// <summary>
  /// Executa de forma atômica a verificação de idempotência do evento de webhook e a atualização da assinatura.
  /// </summary>
  /// <param name="provider">Provedor de origem do evento.</param>
  /// <param name="externalEventId">Identificador único do evento no provedor.</param>
  /// <param name="eventType">Tipo textual do evento para auditoria.</param>
  /// <param name="processedAtUtc">Instante em UTC do processamento.</param>
  /// <param name="applyMutation">Função executada apenas quando o evento ainda não foi processado, retornando a assinatura a persistir (ou <c>null</c> se não houver alteração).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <param name="userId">Identificador opcional da conta LITURG associada ao webhook (ADR-0044).</param>
  /// <returns>Um <see cref="Result{T}"/> indicando se o evento foi processado ou ignorado por duplicidade.</returns>
  Task<Result<WebhookApplyStatus>> ApplyWebhookUpdateAsync(
    SubscriptionProvider provider,
    string externalEventId,
    string eventType,
    DateTimeOffset processedAtUtc,
    Func<CancellationToken, Task<Result<Subscription?>>> applyMutation,
    CancellationToken cancellationToken = default,
    Guid? userId = null);

  /// <summary>
  /// Obtém em lote a assinatura mais recente de cada usuário informado.
  /// </summary>
  Task<IReadOnlyDictionary<Guid, Subscription>> GetLatestByUserIdsAsync(
    IReadOnlyCollection<Guid> userIds,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Lista os identificadores de usuários cuja assinatura mais recente corresponde aos filtros informados.
  /// </summary>
  Task<IReadOnlyList<Guid>> FindUserIdsByLatestFilterAsync(
    SubscriptionStatus? status,
    SubscriptionProvider? provider,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Lista todos os identificadores de usuários que possuem ao menos um registro de assinatura.
  /// </summary>
  Task<IReadOnlyList<Guid>> ListAllUserIdsWithSubscriptionAsync(
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Lista os eventos de webhook processados recentemente para um usuário específico.
  /// </summary>
  Task<IReadOnlyList<ProcessedWebhookRecord>> ListRecentWebhooksByUserIdAsync(
    Guid userId,
    int limit,
    CancellationToken cancellationToken = default);
}

/// <summary>
/// Projeção de domínio de um evento de webhook já processado para exibição administrativa (ADR-0044).
/// </summary>
/// <param name="Provider">Provedor de origem do webhook.</param>
/// <param name="ExternalEventId">Identificador único do evento no provedor.</param>
/// <param name="EventType">Tipo textual original do evento.</param>
/// <param name="ProcessedAtUtc">Instante UTC do processamento.</param>
/// <param name="UserId">Identificador opcional do usuário associado.</param>
public sealed record ProcessedWebhookRecord(
  SubscriptionProvider Provider,
  string ExternalEventId,
  string EventType,
  DateTimeOffset ProcessedAtUtc,
  Guid? UserId);

/// <summary>
/// Dados confirmados pelo provedor externo ao validar um recibo ou sessão de compra.
/// </summary>
/// <param name="Provider">Provedor onde a compra foi validada.</param>
/// <param name="ExternalSubscriptionId">Identificador único da assinatura no provedor.</param>
/// <param name="PlanCode">Código do plano contratado.</param>
/// <param name="Status">Estado confirmado da assinatura.</param>
/// <param name="CurrentPeriodEndUtc">Data e hora em UTC do término do ciclo pago.</param>
public sealed record VerifiedSubscriptionReceipt(
  SubscriptionProvider Provider,
  ExternalSubscriptionId ExternalSubscriptionId,
  PlanCode PlanCode,
  SubscriptionStatus Status,
  DateTimeOffset CurrentPeriodEndUtc);

/// <summary>
/// Porta de infraestrutura para verificação síncrona de recibos de compra junto aos provedores (ADR-0034).
/// </summary>
public interface ISubscriptionReceiptVerifier
{
  /// <summary>
  /// Valida um recibo/token de compra no provedor informado.
  /// </summary>
  Task<Result<VerifiedSubscriptionReceipt>> VerifyAsync(
    SubscriptionProvider provider,
    ReceiptToken receiptToken,
    string? productId,
    CancellationToken cancellationToken = default);
}

/// <summary>
/// Tipo normalizado de transição recebida via webhook de provedor de pagamento.
/// </summary>
public enum SubscriptionWebhookEventKind
{
  /// <summary>
  /// Assinatura ativada ou renovada com novo período pago.
  /// </summary>
  ActivatedOrRenewed = 1,

  /// <summary>
  /// Cobrança em retentativa (período de carência).
  /// </summary>
  EnteredGracePeriod = 2,

  /// <summary>
  /// Renovação automática cancelada pelo usuário.
  /// </summary>
  Canceled = 3,

  /// <summary>
  /// Período pago encerrado sem renovação.
  /// </summary>
  Expired = 4,

  /// <summary>
  /// Estorno ou reembolso com revogação imediata.
  /// </summary>
  Revoked = 5,

  /// <summary>
  /// Evento informativo sem alteração de estado de entitlement.
  /// </summary>
  Ignored = 6
}

/// <summary>
/// Evento normalizado resultante da verificação criptográfica e leitura de um webhook.
/// </summary>
/// <param name="Provider">Provedor de origem.</param>
/// <param name="ExternalEventId">Identificador único do evento para deduplicação.</param>
/// <param name="RawEventType">Nome original do evento no provedor.</param>
/// <param name="Kind">Classificação normalizada da transição.</param>
/// <param name="ExternalSubscriptionId">Identificador externo da assinatura afetada.</param>
/// <param name="UserId">Identificador da conta LITURG quando presente nos metadados do evento.</param>
/// <param name="PlanCode">Código do plano quando informado no evento.</param>
/// <param name="CurrentPeriodEndUtc">Término do ciclo em UTC quando informado no evento.</param>
public sealed record SubscriptionWebhookNotification(
  SubscriptionProvider Provider,
  string ExternalEventId,
  string RawEventType,
  SubscriptionWebhookEventKind Kind,
  ExternalSubscriptionId? ExternalSubscriptionId,
  Guid? UserId,
  PlanCode? PlanCode,
  DateTimeOffset? CurrentPeriodEndUtc);

/// <summary>
/// Porta de infraestrutura para validação criptográfica e interpretação de webhooks de assinatura.
/// </summary>
public interface ISubscriptionWebhookVerifier
{
  /// <summary>
  /// Valida a assinatura criptográfica do webhook e extrai a notificação normalizada.
  /// </summary>
  Task<Result<SubscriptionWebhookNotification>> VerifyAndParseAsync(
    SubscriptionProvider provider,
    string rawPayload,
    IReadOnlyDictionary<string, string> headers,
    CancellationToken cancellationToken = default);
}
