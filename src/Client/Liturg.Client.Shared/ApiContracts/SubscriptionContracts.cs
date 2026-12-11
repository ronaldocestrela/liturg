namespace Liturg.Client.Shared.ApiContracts;

/// <summary>
/// Contrato JSON do estado atual da assinatura retornado por <c>GET /assinaturas/atual</c>
/// e <c>POST /assinaturas/recibos/verificar</c>.
/// </summary>
/// <param name="HasActiveAccess">Indica se o usuário possui acesso pago ativo no servidor.</param>
/// <param name="Status">Estado do ciclo de vida da assinatura, quando existente.</param>
/// <param name="Provider">Provedor onde a assinatura foi contratada.</param>
/// <param name="PlanCode">Código do plano contratado.</param>
/// <param name="CurrentPeriodEndUtc">Data e hora UTC de encerramento do ciclo pago atual.</param>
/// <param name="UpdatedAtUtc">Data e hora UTC da última atualização registrada.</param>
public sealed record CurrentSubscriptionJson(
  bool HasActiveAccess,
  string? Status,
  string? Provider,
  string? PlanCode,
  DateTimeOffset? CurrentPeriodEndUtc,
  DateTimeOffset? UpdatedAtUtc);

/// <summary>
/// Corpo JSON enviado para validação síncrona de recibo pós-compra em <c>POST /assinaturas/recibos/verificar</c>.
/// </summary>
/// <param name="Provider">Identificador do provedor (<c>stripe</c>, <c>google-play</c> ou <c>apple-app-store</c>).</param>
/// <param name="ReceiptToken">Recibo, token de compra ou ID de sessão de checkout.</param>
/// <param name="ProductId">Identificador opcional do produto/plano na loja.</param>
public sealed record VerifyReceiptRequestJson(
  string Provider,
  string ReceiptToken,
  string? ProductId = null);

/// <summary>
/// Corpo JSON enviado para criação de sessão do Portal do Assinante em <c>POST /assinaturas/portal</c>.
/// </summary>
/// <param name="ReturnPath">Rota relativa interna de retorno ao sair do portal (ex.: <c>/conta</c>).</param>
public sealed record CreatePortalSessionRequestJson(string? ReturnPath = null);

/// <summary>
/// Contrato JSON retornado por <c>POST /assinaturas/portal</c> com a URL do Stripe Customer Portal.
/// </summary>
/// <param name="PortalUrl">URL HTTPS temporária do portal de autogestão.</param>
public sealed record PortalSessionJson(string PortalUrl);

/// <summary>
/// Item individual de plano retornado por <c>GET /assinaturas/planos</c>.
/// </summary>
/// <param name="PlanCode">Código interno do plano (ex.: <c>liturg_mensal</c> ou <c>liturg_anual</c>).</param>
/// <param name="DisplayName">Nome editorial em Português exibido no paywall.</param>
/// <param name="BillingInterval">Periodicidade da cobrança (<c>month</c> ou <c>year</c>).</param>
/// <param name="AmountCents">Valor de exibição em centavos.</param>
/// <param name="Currency">Código ISO-4217 da moeda (ex.: <c>BRL</c>).</param>
/// <param name="FormattedPrice">Valor formatado para exibição ao usuário (ex.: <c>R$ 14,90</c>).</param>
/// <param name="TrialDays">Dias de degustação gratuita (<c>0</c> quando não houver).</param>
/// <param name="IsHighlighted">Indica se o plano deve receber destaque visual no paywall.</param>
public sealed record SubscriptionPlanItemJson(
  string PlanCode,
  string DisplayName,
  string BillingInterval,
  int AmountCents,
  string Currency,
  string FormattedPrice,
  int TrialDays,
  bool IsHighlighted);

/// <summary>
/// Catálogo JSON de planos retornado por <c>GET /assinaturas/planos</c>.
/// </summary>
/// <param name="IsWebCheckoutEnabled">Indica se o checkout Web está habilitado no servidor.</param>
/// <param name="Provider">Provedor Web ativo (ex.: <c>stripe</c>).</param>
/// <param name="Plans">Lista ordenada de planos disponíveis para contratação.</param>
public sealed record SubscriptionPlansJson(
  bool IsWebCheckoutEnabled,
  string Provider,
  IReadOnlyList<SubscriptionPlanItemJson> Plans);

/// <summary>
/// Corpo JSON enviado para criação dinâmica de sessão de checkout em <c>POST /assinaturas/checkout</c>.
/// </summary>
/// <param name="PlanCode">Código do plano selecionado (ex.: <c>liturg_mensal</c> ou <c>liturg_anual</c>).</param>
/// <param name="ReturnPath">Rota relativa interna de retorno pós-checkout (ex.: <c>/assistente</c>).</param>
public sealed record CreateCheckoutSessionRequestJson(
  string PlanCode,
  string? ReturnPath = null);

/// <summary>
/// Contrato JSON retornado por <c>POST /assinaturas/checkout</c> com a URL do checkout hospedado.
/// </summary>
/// <param name="CheckoutUrl">URL HTTPS de redirecionamento ao checkout hospedado.</param>
/// <param name="SessionId">Identificador único da sessão no provedor (ex.: <c>cs_...</c>).</param>
/// <param name="Provider">Provedor de pagamento utilizado (ex.: <c>stripe</c>).</param>
public sealed record CheckoutSessionJson(
  string CheckoutUrl,
  string SessionId,
  string Provider);
