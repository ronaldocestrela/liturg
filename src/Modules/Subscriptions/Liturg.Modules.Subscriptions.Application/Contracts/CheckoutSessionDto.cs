namespace Liturg.Modules.Subscriptions.Application.Contracts;

/// <summary>
/// Resultado da criação de uma sessão de checkout hospedada retornada ao cliente para redirecionamento.
/// </summary>
/// <param name="CheckoutUrl">URL HTTPS da sessão de checkout hospedada no provedor.</param>
/// <param name="SessionId">Identificador único da sessão criada no provedor (ex.: <c>cs_...</c>).</param>
/// <param name="Provider">Identificador textual do provedor de pagamento (ex.: <c>stripe</c>).</param>
public sealed record CheckoutSessionDto(
  string CheckoutUrl,
  string SessionId,
  string Provider);
