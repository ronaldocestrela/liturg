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
  /// Verifica de forma leve se um evento de webhook já foi processado anteriormente para evitar chamadas externas desnecessárias.
  /// </summary>
  /// <param name="provider">Provedor de origem do evento.</param>
  /// <param name="externalEventId">Identificador único do evento no provedor.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><c>true</c> quando o evento já consta em <c>ProcessedWebhookEvents</c>; caso contrário, <c>false</c>.</returns>
  Task<bool> HasProcessedWebhookEventAsync(
    SubscriptionProvider provider,
    string externalEventId,
    CancellationToken cancellationToken = default);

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
/// <param name="ExternalCustomerId">Identificador externo opcional do cliente de cobrança associado (ex.: <c>cus_...</c>).</param>
/// <param name="ExpectedUserId">Identificador opcional da conta LITURG confirmado nos metadados ou <c>client_reference_id</c> do provedor.</param>
public sealed record VerifiedSubscriptionReceipt(
  SubscriptionProvider Provider,
  ExternalSubscriptionId ExternalSubscriptionId,
  PlanCode PlanCode,
  SubscriptionStatus Status,
  DateTimeOffset CurrentPeriodEndUtc,
  ExternalCustomerId? ExternalCustomerId = null,
  Guid? ExpectedUserId = null);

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
/// <param name="ExternalCustomerId">Identificador externo opcional do cliente de cobrança associado (ex.: <c>cus_...</c>).</param>
/// <param name="ExternalInvoiceId">Identificador externo opcional da fatura associada em eventos de cobrança (ex.: <c>in_...</c>).</param>
/// <param name="ExternalChargeId">Identificador externo opcional da cobrança associada em eventos de disputa/reembolso (ex.: <c>ch_...</c>).</param>
/// <param name="ProviderPriceId">Identificador externo opcional do preço/plano no provedor (ex.: <c>price_...</c>).</param>
public sealed record SubscriptionWebhookNotification(
  SubscriptionProvider Provider,
  string ExternalEventId,
  string RawEventType,
  SubscriptionWebhookEventKind Kind,
  ExternalSubscriptionId? ExternalSubscriptionId,
  Guid? UserId,
  PlanCode? PlanCode,
  DateTimeOffset? CurrentPeriodEndUtc,
  ExternalCustomerId? ExternalCustomerId = null,
  string? ExternalInvoiceId = null,
  string? ExternalChargeId = null,
  string? ProviderPriceId = null);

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

/// <summary>
/// Contrato de persistência do agregado <see cref="BillingCustomer"/> no schema <c>subscriptions</c> (ADR-0049).
/// </summary>
public interface IBillingCustomerRepository
{
  /// <summary>
  /// Localiza o cliente de cobrança de uma conta LITURG para o provedor informado.
  /// </summary>
  /// <param name="userId">Identificador da conta LITURG.</param>
  /// <param name="provider">Provedor de pagamento.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  Task<BillingCustomer?> GetByUserAsync(
    Guid userId,
    SubscriptionProvider provider,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Localiza o cliente de cobrança a partir do par provedor e identificador externo (ex.: <c>cus_...</c>).
  /// </summary>
  /// <param name="provider">Provedor de pagamento.</param>
  /// <param name="externalCustomerId">Identificador do cliente no provedor externo.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  Task<BillingCustomer?> GetByExternalCustomerIdAsync(
    SubscriptionProvider provider,
    ExternalCustomerId externalCustomerId,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Insere ou atualiza o vínculo de cliente de cobrança preservando a unicidade no provedor.
  /// </summary>
  /// <param name="customer">Agregado de cliente de cobrança a persistir.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result"/> indicando sucesso ou conflito de unicidade.</returns>
  Task<Result> UpsertAsync(
    BillingCustomer customer,
    CancellationToken cancellationToken = default);
}

/// <summary>
/// Plano resolvido no catálogo de um provedor contendo seus metadados de domínio e o identificador externo de preço.
/// </summary>
/// <param name="Option">Metadados validados do plano para exibição e domínio.</param>
/// <param name="ProviderPriceId">Identificador do preço no provedor externo (ex.: <c>price_...</c> na Stripe).</param>
public sealed record ResolvedPaymentPlan(
  SubscriptionPlanOption Option,
  string ProviderPriceId);

/// <summary>
/// Porta de catálogo de planos de assinatura desacoplada do provedor de pagamento (ADR-0049).
/// </summary>
public interface IPaymentPlanCatalog
{
  /// <summary>
  /// Indica se o provedor informado está habilitado para contratação no servidor.
  /// </summary>
  /// <param name="provider">Provedor de pagamento consultado.</param>
  bool IsProviderEnabled(SubscriptionProvider provider);

  /// <summary>
  /// Lista os planos habilitados e configurados com preço válido para o provedor informado.
  /// </summary>
  /// <param name="provider">Provedor de pagamento consultado.</param>
  IReadOnlyList<SubscriptionPlanOption> ListEnabledPlans(SubscriptionProvider provider);

  /// <summary>
  /// Resolve um <see cref="PlanCode"/> para sua opção de domínio e identificador externo de preço no provedor.
  /// </summary>
  /// <param name="provider">Provedor de pagamento alvo.</param>
  /// <param name="planCode">Código do plano solicitado.</param>
  /// <returns>Um <see cref="Result{T}"/> com o plano resolvido ou erro previsível de indisponibilidade/não encontrado.</returns>
  Result<ResolvedPaymentPlan> ResolvePlan(SubscriptionProvider provider, PlanCode planCode);

  /// <summary>
  /// Resolve o <see cref="PlanCode"/> de domínio correspondente a um identificador externo de preço (<c>price_...</c>) do provedor.
  /// </summary>
  /// <param name="provider">Provedor de pagamento de origem.</param>
  /// <param name="providerPriceId">Identificador externo do objeto Price no provedor.</param>
  /// <returns>O <see cref="PlanCode"/> correspondente quando mapeado no catálogo; caso contrário, <c>null</c>.</returns>
  PlanCode? ResolvePlanCodeByPriceId(SubscriptionProvider provider, string providerPriceId);
}

/// <summary>
/// Parâmetros desacoplados para criação de uma sessão de checkout de assinatura recorrente em um gateway (ADR-0049).
/// </summary>
/// <param name="Provider">Provedor de pagamento selecionado.</param>
/// <param name="UserId">Identificador da conta LITURG contratante.</param>
/// <param name="CustomerEmail">E-mail da conta LITURG para criação ou associação do cliente no gateway.</param>
/// <param name="ExistingExternalCustomerId">Identificador externo já persistido do cliente, quando existir.</param>
/// <param name="PlanCode">Código interno do plano selecionado.</param>
/// <param name="ProviderPriceId">Identificador do objeto Price no provedor externo.</param>
/// <param name="TrialDays">Dias de degustação aplicáveis quando elegível (<c>0</c> para cobrança imediata).</param>
/// <param name="ReturnPath">Rota relativa interna validada para retorno pós-checkout (ex.: <c>/assistente</c>).</param>
/// <param name="IdempotencyKey">Chave determinística de idempotência para evitar criação duplicada de sessão.</param>
public sealed record CreateSubscriptionCheckoutRequest(
  SubscriptionProvider Provider,
  Guid UserId,
  string? CustomerEmail,
  ExternalCustomerId? ExistingExternalCustomerId,
  PlanCode PlanCode,
  string ProviderPriceId,
  int TrialDays,
  string ReturnPath,
  string IdempotencyKey);

/// <summary>
/// Resultado da criação de uma sessão de checkout recorrente em um gateway de pagamento.
/// </summary>
/// <param name="Provider">Provedor que originou a sessão.</param>
/// <param name="SessionId">Identificador da sessão de checkout no provedor (ex.: <c>cs_...</c>).</param>
/// <param name="CheckoutUrl">URL HTTPS hospedada para redirecionamento do assinante.</param>
/// <param name="ExternalCustomerId">Identificador externo do cliente criado ou reutilizado no provedor.</param>
public sealed record PaymentCheckoutSessionResult(
  SubscriptionProvider Provider,
  string SessionId,
  CheckoutSessionUrl CheckoutUrl,
  ExternalCustomerId ExternalCustomerId);

/// <summary>
/// Porta multi-gateway para criação de sessões de checkout de assinaturas recorrentes (ADR-0049).
/// </summary>
public interface IPaymentCheckoutGateway
{
  /// <summary>
  /// Cria uma sessão de checkout recorrente garantindo criação ou reuso do cliente externo.
  /// </summary>
  /// <param name="request">Parâmetros da sessão de checkout.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com os dados da sessão criada ou erro previsível.</returns>
  Task<Result<PaymentCheckoutSessionResult>> CreateSubscriptionCheckoutAsync(
    CreateSubscriptionCheckoutRequest request,
    CancellationToken cancellationToken = default);
}

/// <summary>
/// Parâmetros para criação de sessão do portal de autogestão de assinatura no provedor externo.
/// </summary>
/// <param name="Provider">Provedor de pagamento onde o cliente possui assinatura.</param>
/// <param name="ExternalCustomerId">Identificador externo do cliente de cobrança.</param>
/// <param name="ReturnPath">Rota relativa interna validada para retorno ao sair do portal (ex.: <c>/conta</c>).</param>
/// <param name="IdempotencyKey">Chave determinística opcional de idempotência para evitar sessões duplicadas em cliques repetidos (ADR-0050).</param>
public sealed record CreateCustomerPortalSessionRequest(
  SubscriptionProvider Provider,
  ExternalCustomerId ExternalCustomerId,
  string ReturnPath,
  string? IdempotencyKey = null);

/// <summary>
/// Resultado da criação de sessão do portal de autogestão de assinatura.
/// </summary>
/// <param name="Provider">Provedor que gerou a sessão.</param>
/// <param name="PortalUrl">URL HTTPS temporária para redirecionamento ao portal do assinante.</param>
public sealed record PaymentCustomerPortalSessionResult(
  SubscriptionProvider Provider,
  BillingPortalUrl PortalUrl);

/// <summary>
/// Porta multi-gateway para criação de sessões do portal de autogestão do assinante (ADR-0049).
/// </summary>
public interface IPaymentCustomerPortalGateway
{
  /// <summary>
  /// Cria uma sessão temporária do portal de autogestão de assinatura.
  /// </summary>
  /// <param name="request">Parâmetros da sessão do portal.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com a URL do portal ou erro previsível.</returns>
  Task<Result<PaymentCustomerPortalSessionResult>> CreatePortalSessionAsync(
    CreateCustomerPortalSessionRequest request,
    CancellationToken cancellationToken = default);
}

/// <summary>
/// Fotografia autoritativa do estado de uma assinatura consultada diretamente no provedor externo para reconciliação.
/// </summary>
/// <param name="Provider">Provedor consultado.</param>
/// <param name="ExternalSubscriptionId">Identificador externo da assinatura.</param>
/// <param name="ExternalCustomerId">Identificador externo do cliente associado, quando retornado pelo provedor.</param>
/// <param name="PlanCode">Código do plano mapeado para o domínio LITURG.</param>
/// <param name="Status">Estado normalizado da assinatura.</param>
/// <param name="CurrentPeriodEndUtc">Data e hora em UTC de encerramento do ciclo vigente.</param>
/// <param name="UserId">Identificador opcional da conta LITURG encontrado nos metadados da assinatura no provedor.</param>
public sealed record ReconciledSubscriptionSnapshot(
  SubscriptionProvider Provider,
  ExternalSubscriptionId ExternalSubscriptionId,
  ExternalCustomerId? ExternalCustomerId,
  PlanCode PlanCode,
  SubscriptionStatus Status,
  DateTimeOffset CurrentPeriodEndUtc,
  Guid? UserId = null);

/// <summary>
/// Porta multi-gateway para consulta autoritativa e reconciliação de assinatura junto ao provedor externo (ADR-0049).
/// </summary>
public interface ISubscriptionReconciliationGateway
{
  /// <summary>
  /// Consulta o estado atual da assinatura diretamente no provedor externo.
  /// </summary>
  /// <param name="provider">Provedor de pagamento.</param>
  /// <param name="externalSubscriptionId">Identificador da assinatura no provedor.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com a fotografia atual da assinatura ou erro previsível.</returns>
  Task<Result<ReconciledSubscriptionSnapshot>> FetchSubscriptionAsync(
    SubscriptionProvider provider,
    ExternalSubscriptionId externalSubscriptionId,
    CancellationToken cancellationToken = default);
}

/// <summary>
/// Contexto resolvido junto ao provedor externo para eventos de cobrança ou disputa que não carregam a assinatura diretamente.
/// </summary>
/// <param name="ExternalSubscriptionId">Identificador externo da assinatura associada, quando localizado.</param>
/// <param name="ExternalCustomerId">Identificador externo do cliente de cobrança associado, quando localizado.</param>
public sealed record ResolvedWebhookChargeContext(
  ExternalSubscriptionId? ExternalSubscriptionId,
  ExternalCustomerId? ExternalCustomerId);

/// <summary>
/// Porta multi-gateway para enriquecimento sob demanda de metadados ausentes em eventos de cobrança ou disputa (ADR-0049).
/// </summary>
public interface ISubscriptionWebhookEnricher
{
  /// <summary>
  /// Resolve o identificador da assinatura e do cliente externo a partir de uma fatura ou cobrança no provedor.
  /// </summary>
  /// <param name="provider">Provedor de pagamento de origem.</param>
  /// <param name="externalInvoiceId">Identificador externo da fatura (ex.: <c>in_...</c>), quando disponível.</param>
  /// <param name="externalChargeId">Identificador externo da cobrança (ex.: <c>ch_...</c>), quando disponível.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com o contexto resolvido ou erro transitório de integração.</returns>
  Task<Result<ResolvedWebhookChargeContext>> ResolveChargeContextAsync(
    SubscriptionProvider provider,
    string? externalInvoiceId,
    string? externalChargeId,
    CancellationToken cancellationToken = default);
}
