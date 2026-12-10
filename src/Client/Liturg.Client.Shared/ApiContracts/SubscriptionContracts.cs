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
