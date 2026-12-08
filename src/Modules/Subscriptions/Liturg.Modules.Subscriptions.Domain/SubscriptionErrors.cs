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
}
