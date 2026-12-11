namespace Liturg.Modules.Subscriptions.Application.Contracts;

/// <summary>
/// Resultado da criação de uma sessão do portal de autogestão do assinante (Stripe Customer Portal).
/// </summary>
/// <param name="PortalUrl">URL HTTPS temporária para redirecionamento do assinante ao portal de cobrança.</param>
public sealed record CustomerPortalSessionDto(string PortalUrl);
