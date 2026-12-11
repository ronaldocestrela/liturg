using Liturg.Modules.Subscriptions.Application;
using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.Modules.Subscriptions.Domain;

namespace Liturg.Modules.Subscriptions.Api;

/// <summary>
/// Item individual de plano exposto no catálogo público de assinaturas sem revelar <c>price_...</c> interno do provedor.
/// </summary>
/// <param name="PlanCode">Código interno do plano (ex.: <c>liturg_mensal</c>).</param>
/// <param name="DisplayName">Nome editorial em Português exibido na interface.</param>
/// <param name="BillingInterval">Periodicidade da cobrança (<c>month</c> ou <c>year</c>).</param>
/// <param name="AmountCents">Valor de exibição em centavos.</param>
/// <param name="Currency">Código ISO-4217 da moeda (ex.: <c>BRL</c>).</param>
/// <param name="FormattedPrice">Valor formatado para exibição ao usuário (ex.: <c>R$ 14,90</c>).</param>
/// <param name="TrialDays">Quantidade de dias de degustação gratuita (<c>0</c> quando não houver).</param>
/// <param name="IsHighlighted">Indica se o plano possui destaque visual no paywall.</param>
public sealed record SubscriptionPlanItemResponse(
  string PlanCode,
  string DisplayName,
  string BillingInterval,
  int AmountCents,
  string Currency,
  string FormattedPrice,
  int TrialDays,
  bool IsHighlighted)
{
  /// <summary>
  /// Converte <see cref="SubscriptionPlanDto"/> para o contrato HTTP.
  /// </summary>
  public static SubscriptionPlanItemResponse FromDto(SubscriptionPlanDto dto) =>
    new(
      dto.PlanCode,
      dto.DisplayName,
      dto.BillingInterval,
      dto.AmountCents,
      dto.Currency,
      dto.FormattedPrice,
      dto.TrialDays,
      dto.IsHighlighted);
}

/// <summary>
/// Catálogo HTTP de planos disponíveis para contratação via gateway Web.
/// </summary>
/// <param name="IsWebCheckoutEnabled">Indica se o checkout Web está habilitado no servidor.</param>
/// <param name="Provider">Provedor Web ativo (ex.: <c>stripe</c>).</param>
/// <param name="Plans">Lista de planos disponíveis.</param>
public sealed record SubscriptionPlansResponse(
  bool IsWebCheckoutEnabled,
  string Provider,
  IReadOnlyList<SubscriptionPlanItemResponse> Plans)
{
  /// <summary>
  /// Converte <see cref="SubscriptionPlansCatalogDto"/> para o contrato HTTP.
  /// </summary>
  public static SubscriptionPlansResponse FromDto(SubscriptionPlansCatalogDto dto) =>
    new(
      dto.IsWebCheckoutEnabled,
      dto.Provider,
      dto.Plans.Select(SubscriptionPlanItemResponse.FromDto).ToList());
}

/// <summary>
/// Requisição autenticada para criar uma sessão de checkout recorrente.
/// </summary>
/// <param name="PlanCode">Código do plano selecionado (ex.: <c>liturg_mensal</c> ou <c>liturg_anual</c>).</param>
/// <param name="ReturnPath">Rota relativa interna de retorno pós-checkout (<c>/assistente</c> ou <c>/conta</c>).</param>
public sealed record CreateCheckoutSessionRequest(
  string PlanCode,
  string? ReturnPath = null);

/// <summary>
/// Contrato HTTP retornado após a criação de uma sessão de checkout hospedada.
/// </summary>
/// <param name="CheckoutUrl">URL HTTPS para redirecionamento do assinante ao checkout hospedado.</param>
/// <param name="SessionId">Identificador único da sessão no provedor (ex.: <c>cs_...</c>).</param>
/// <param name="Provider">Provedor de pagamento utilizado (ex.: <c>stripe</c>).</param>
public sealed record CreateCheckoutSessionResponse(
  string CheckoutUrl,
  string SessionId,
  string Provider)
{
  /// <summary>
  /// Converte <see cref="CheckoutSessionDto"/> para o contrato HTTP.
  /// </summary>
  public static CreateCheckoutSessionResponse FromDto(CheckoutSessionDto dto) =>
    new(dto.CheckoutUrl, dto.SessionId, dto.Provider);
}

/// <summary>
/// Requisição autenticada para abrir uma sessão no Portal do Assinante (Stripe Customer Portal).
/// </summary>
/// <param name="ReturnPath">Rota relativa interna de retorno ao sair do portal (<c>/conta</c> ou <c>/assistente</c>).</param>
public sealed record CreatePortalSessionRequest(string? ReturnPath = null);

/// <summary>
/// Contrato HTTP retornado após a criação de uma sessão do Portal do Assinante.
/// </summary>
/// <param name="PortalUrl">URL HTTPS temporária para redirecionamento ao Stripe Customer Portal.</param>
public sealed record CreatePortalSessionResponse(string PortalUrl)
{
  /// <summary>
  /// Converte <see cref="CustomerPortalSessionDto"/> para o contrato HTTP.
  /// </summary>
  public static CreatePortalSessionResponse FromDto(CustomerPortalSessionDto dto) =>
    new(dto.PortalUrl);
}

/// <summary>
/// Requisição para validação síncrona de recibo de compra pós-checkout.
/// </summary>
/// <param name="Provider">Provedor de pagamento (<c>stripe</c>, <c>google-play</c> ou <c>apple-app-store</c>).</param>
/// <param name="ReceiptToken">Recibo, token de compra ou ID de sessão de checkout.</param>
/// <param name="ProductId">Identificador opcional do produto/plano na loja.</param>
public sealed record VerifyReceiptRequest(
  string Provider,
  string ReceiptToken,
  string? ProductId = null);

/// <summary>
/// Contrato HTTP com o estado atual da assinatura do usuário autenticado.
/// </summary>
/// <param name="HasActiveAccess">Indica se o usuário possui acesso pago ativo no servidor.</param>
/// <param name="Status">Estado atual do ciclo de vida da assinatura, quando existente.</param>
/// <param name="Provider">Provedor de pagamento onde a assinatura foi contratada.</param>
/// <param name="PlanCode">Código do plano contratado.</param>
/// <param name="CurrentPeriodEndUtc">Data e hora em UTC de encerramento do ciclo pago atual.</param>
/// <param name="UpdatedAtUtc">Data e hora em UTC da última atualização registrada.</param>
public sealed record CurrentSubscriptionResponse(
  bool HasActiveAccess,
  string? Status,
  string? Provider,
  string? PlanCode,
  DateTimeOffset? CurrentPeriodEndUtc,
  DateTimeOffset? UpdatedAtUtc)
{
  /// <summary>
  /// Converte <see cref="CurrentSubscriptionDto"/> para o contrato HTTP.
  /// </summary>
  public static CurrentSubscriptionResponse FromDto(CurrentSubscriptionDto dto) =>
    new(
      dto.HasActiveAccess,
      dto.Status?.ToString(),
      dto.Provider?.ToString(),
      dto.PlanCode,
      dto.CurrentPeriodEndUtc,
      dto.UpdatedAtUtc);
}

/// <summary>
/// Contrato HTTP retornado ao validar acesso exclusivo de assinantes.
/// </summary>
/// <param name="HasActiveAccess">Indica acesso ativo confirmado no servidor.</param>
/// <param name="PlanCode">Código do plano vigente.</param>
/// <param name="CurrentPeriodEndUtc">Término do ciclo pago atual em UTC.</param>
public sealed record SubscriptionAccessResponse(
  bool HasActiveAccess,
  string? PlanCode,
  DateTimeOffset? CurrentPeriodEndUtc)
{
  /// <summary>
  /// Converte <see cref="SubscriptionAccessDto"/> para o contrato HTTP.
  /// </summary>
  public static SubscriptionAccessResponse FromDto(SubscriptionAccessDto dto) =>
    new(dto.HasActiveAccess, dto.PlanCode, dto.CurrentPeriodEndUtc);
}

/// <summary>
/// Contrato HTTP de confirmação de recebimento e processamento de webhook de assinatura.
/// </summary>
/// <param name="Status">Indica se o evento foi processado (<c>Processed</c>) ou ignorado por idempotência (<c>Duplicate</c>).</param>
/// <param name="EventId">Identificador externo do evento recebido.</param>
/// <param name="EventKind">Classificação normalizada aplicada ao evento.</param>
public sealed record WebhookAckResponse(
  string Status,
  string EventId,
  string EventKind)
{
  /// <summary>
  /// Converte <see cref="WebhookProcessingResult"/> para o contrato HTTP.
  /// </summary>
  public static WebhookAckResponse FromResult(WebhookProcessingResult result) =>
    new(result.Status.ToString(), result.EventId, result.EventKind.ToString());
}
