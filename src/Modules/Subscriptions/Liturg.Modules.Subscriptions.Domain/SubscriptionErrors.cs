using Liturg.SharedKernel;

namespace Liturg.Modules.Subscriptions.Domain;

/// <summary>
/// Catálogo centralizado de erros previsíveis do domínio e da aplicação do módulo Subscriptions.
/// </summary>
public static class SubscriptionErrors
{
  /// <summary>
  /// Identificador de usuário inválido ou vazio.
  /// </summary>
  public static readonly Error InvalidUserId = new(
    "subscriptions.invalid_user",
    "Identificador de usuário inválido.",
    ErrorType.Validation);

  /// <summary>
  /// Código de plano ausente ou acima do limite permitido.
  /// </summary>
  public static readonly Error InvalidPlanCode = new(
    "subscriptions.invalid_plan_code",
    "Código de plano inválido.",
    ErrorType.Validation);

  /// <summary>
  /// Identificador externo da assinatura no provedor inválido.
  /// </summary>
  public static readonly Error InvalidExternalSubscriptionId = new(
    "subscriptions.invalid_external_id",
    "Identificador externo da assinatura inválido.",
    ErrorType.Validation);

  /// <summary>
  /// Token ou recibo de compra ausente ou fora do formato esperado.
  /// </summary>
  public static readonly Error InvalidReceiptToken = new(
    "subscriptions.invalid_receipt",
    "Recibo ou token de compra inválido.",
    ErrorType.Validation);

  /// <summary>
  /// Provedor de pagamento desconhecido ou não suportado.
  /// </summary>
  public static readonly Error InvalidProvider = new(
    "subscriptions.invalid_provider",
    "Provedor de assinatura não suportado.",
    ErrorType.Validation);

  /// <summary>
  /// Período de vigência inválido para a operação solicitada.
  /// </summary>
  public static readonly Error InvalidPeriod = new(
    "subscriptions.invalid_period",
    "Data de término do ciclo da assinatura inválida.",
    ErrorType.Validation);

  /// <summary>
  /// Transição de estado não permitida pela máquina de estados da assinatura.
  /// </summary>
  public static readonly Error InvalidStateTransition = new(
    "subscriptions.invalid_transition",
    "Transição de estado não permitida para a assinatura atual.",
    ErrorType.Conflict);

  /// <summary>
  /// Usuário autenticado não possui assinatura ativa que autorize o acesso ao recurso.
  /// </summary>
  public static readonly Error InactiveSubscription = new(
    "subscriptions.inactive",
    "Assinatura ativa obrigatória para acessar este recurso.",
    ErrorType.Forbidden);

  /// <summary>
  /// Assinatura não localizada para o identificador informado.
  /// </summary>
  public static readonly Error NotFound = new(
    "subscriptions.not_found",
    "Assinatura não encontrada.",
    ErrorType.NotFound);

  /// <summary>
  /// Recibo ou assinatura externa já vinculada a outra conta LITURG.
  /// </summary>
  public static readonly Error ReceiptAlreadyLinkedToAnotherUser = new(
    "subscriptions.receipt_already_linked",
    "Esta assinatura já está vinculada a outra conta.",
    ErrorType.Conflict);

  /// <summary>
  /// Provedor de pagamento desabilitado ou sem credenciais configuradas no servidor.
  /// </summary>
  public static readonly Error ProviderUnavailable = new(
    "subscriptions.provider_unavailable",
    "O provedor de pagamento informado não está habilitado no momento.",
    ErrorType.ExternalFailure);

  /// <summary>
  /// Falha ao validar o recibo de compra junto ao provedor externo.
  /// </summary>
  public static readonly Error ReceiptVerificationFailed = new(
    "subscriptions.receipt_verification_failed",
    "Não foi possível confirmar o recibo junto ao provedor de pagamento.",
    ErrorType.ExternalFailure);

  /// <summary>
  /// Assinatura criptográfica do webhook ausente, expirada ou inválida.
  /// </summary>
  public static readonly Error InvalidWebhookSignature = new(
    "subscriptions.invalid_webhook_signature",
    "Assinatura criptográfica do webhook inválida.",
    ErrorType.Unauthorized);

  /// <summary>
  /// Corpo do webhook malformado ou sem os campos mínimos esperados.
  /// </summary>
  public static readonly Error InvalidWebhookPayload = new(
    "subscriptions.invalid_webhook_payload",
    "Conteúdo do webhook inválido.",
    ErrorType.Validation);

  /// <summary>
  /// Identificador externo de cliente de cobrança ausente ou acima do limite permitido.
  /// </summary>
  public static readonly Error InvalidExternalCustomerId = new(
    "subscriptions.invalid_external_customer_id",
    "Identificador externo do cliente de cobrança inválido.",
    ErrorType.Validation);

  /// <summary>
  /// URL da sessão de checkout ausente, malformada ou fora do esquema HTTPS obrigatório.
  /// </summary>
  public static readonly Error InvalidCheckoutSessionUrl = new(
    "subscriptions.invalid_checkout_session_url",
    "URL da sessão de checkout inválida.",
    ErrorType.Validation);

  /// <summary>
  /// URL da sessão do portal de cobrança ausente, malformada ou fora do esquema HTTPS obrigatório.
  /// </summary>
  public static readonly Error InvalidBillingPortalUrl = new(
    "subscriptions.invalid_billing_portal_url",
    "URL do portal do assinante inválida.",
    ErrorType.Validation);

  /// <summary>
  /// Metadados de opção de plano de assinatura inválidos.
  /// </summary>
  public static readonly Error InvalidPlanOption = new(
    "subscriptions.invalid_plan_option",
    "Dados do plano de assinatura inválidos.",
    ErrorType.Validation);

  /// <summary>
  /// Plano solicitado não encontrado ou não habilitado no catálogo do provedor.
  /// </summary>
  public static readonly Error PlanNotFound = new(
    "subscriptions.plan_not_found",
    "Plano de assinatura não encontrado ou indisponível.",
    ErrorType.NotFound);

  /// <summary>
  /// Conflito de unicidade ao vincular um cliente de cobrança externo a uma conta LITURG.
  /// </summary>
  public static readonly Error BillingCustomerConflict = new(
    "subscriptions.billing_customer_conflict",
    "Cliente de cobrança já vinculado a outra conta ou provedor.",
    ErrorType.Conflict);

  /// <summary>
  /// Cliente de cobrança não localizado para o usuário e provedor informados.
  /// </summary>
  public static readonly Error BillingCustomerNotFound = new(
    "subscriptions.billing_customer_not_found",
    "Cliente de cobrança não encontrado para esta conta.",
    ErrorType.NotFound);

  /// <summary>
  /// Rota de retorno informada para o checkout está fora da lista branca interna permitida.
  /// </summary>
  public static readonly Error InvalidReturnPath = new(
    "subscriptions.invalid_return_path",
    "Rota de retorno inválida para o fluxo de checkout.",
    ErrorType.Validation);

  /// <summary>
  /// Usuário já possui uma assinatura ativa ou em período de carência e deve utilizar o Portal do Assinante.
  /// </summary>
  public static readonly Error ActiveSubscriptionAlreadyExists = new(
    "subscriptions.active_subscription_exists",
    "Você já possui uma assinatura vigente. Utilize o Portal do Assinante para gerenciar ou alterar seu plano.",
    ErrorType.Conflict);

  /// <summary>
  /// Falha ao criar uma sessão de checkout recorrente junto ao provedor externo.
  /// </summary>
  public static readonly Error CheckoutCreationFailed = new(
    "subscriptions.checkout_creation_failed",
    "Não foi possível iniciar a sessão de pagamento no momento. Tente novamente em instantes.",
    ErrorType.ExternalFailure);

  /// <summary>
  /// URL pública da aplicação Web ausente ou inválida para compor as URLs de retorno do gateway.
  /// </summary>
  public static readonly Error WebPublicUrlNotConfigured = new(
    "subscriptions.web_public_url_not_configured",
    "URL pública da aplicação não configurada para o fluxo de checkout.",
    ErrorType.ExternalFailure);

  /// <summary>
  /// Sessão de checkout ou recibo pertence a outra conta LITURG.
  /// </summary>
  public static readonly Error ReceiptOwnershipMismatch = new(
    "subscriptions.receipt_ownership_mismatch",
    "Esta sessão de pagamento não pertence à conta autenticada.",
    ErrorType.Forbidden);

  /// <summary>
  /// Sessão de checkout ainda não possui pagamento confirmado no provedor.
  /// </summary>
  public static readonly Error CheckoutPaymentNotCompleted = new(
    "subscriptions.checkout_payment_not_completed",
    "O pagamento desta sessão de checkout ainda não foi confirmado.",
    ErrorType.Validation);

  /// <summary>
  /// Falha transitória ao consultar o provedor externo para enriquecer dados de um evento de webhook.
  /// </summary>
  public static readonly Error WebhookEnrichmentFailed = new(
    "subscriptions.webhook_enrichment_failed",
    "Não foi possível consultar o provedor externo para enriquecer o evento de webhook no momento.",
    ErrorType.ExternalFailure);

  /// <summary>
  /// Assinatura vinculada a um provedor sem suporte ao portal de cobrança Web (ex.: cortesia manual ou loja mobile).
  /// </summary>
  public static readonly Error PortalNotAvailableForProvider = new(
    "subscriptions.portal_not_available_for_provider",
    "O portal de autogestão online está disponível apenas para assinaturas contratadas pela Web (Stripe).",
    ErrorType.Conflict);

  /// <summary>
  /// Falha ao criar uma sessão do portal do assinante junto ao provedor externo.
  /// </summary>
  public static readonly Error PortalCreationFailed = new(
    "subscriptions.portal_creation_failed",
    "Não foi possível abrir o portal de gerenciamento da assinatura no momento. Tente novamente em instantes.",
    ErrorType.ExternalFailure);

  /// <summary>
  /// Reconciliação externa indisponível para assinaturas vinculadas a provedor sem suporte a consulta server-side.
  /// </summary>
  public static readonly Error ReconciliationNotSupportedForProvider = new(
    "subscriptions.reconciliation_not_supported",
    "A reconciliação direta com gateway está disponível apenas para assinaturas Stripe.",
    ErrorType.Conflict);
}
