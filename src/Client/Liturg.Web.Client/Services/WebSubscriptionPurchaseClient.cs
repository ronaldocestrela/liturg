using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Liturg.SharedKernel;
using Microsoft.AspNetCore.Components;

namespace Liturg.Web.Client.Services;

/// <summary>
/// Integração Web/PWA para contratação de assinatura via criação dinâmica de Stripe Checkout Session
/// em <c>POST /assinaturas/checkout</c>, com redirecionamento autenticado e sincronização automática
/// do <c>session_id</c> no retorno (ADR-0034 / ADR-0049 / ADR-0050).
/// </summary>
public sealed class WebSubscriptionPurchaseClient : ISubscriptionPurchaseClient
{
  private readonly NavigationManager _navigation;
  private readonly SubscriptionsApiClient _api;

  /// <summary>
  /// Inicializa o cliente de assinatura Web com navegação Blazor e cliente HTTP do módulo <c>Subscriptions</c>.
  /// </summary>
  /// <param name="navigation">Gerenciador de navegação Blazor para redirecionamento ao checkout hospedado.</param>
  /// <param name="api">Cliente HTTP autenticado de assinaturas.</param>
  public WebSubscriptionPurchaseClient(NavigationManager navigation, SubscriptionsApiClient api)
  {
    _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
    _api = api ?? throw new ArgumentNullException(nameof(api));
  }

  /// <inheritdoc />
  public bool IsSupported => true;

  /// <inheritdoc />
  public bool UsesServerPlanCatalog => true;

  /// <inheritdoc />
  public async Task<Result<SubscriptionPurchaseOutcome>> StartSubscriptionAsync(
    string? planCode,
    string? returnPath,
    CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(planCode))
    {
      return Result.Failure<SubscriptionPurchaseOutcome>(new Error(
        "subscriptions.plan_required",
        "Selecione um plano antes de continuar para o pagamento.",
        ErrorType.Validation));
    }

    var effectiveReturnPath = string.IsNullOrWhiteSpace(returnPath) ? "/assistente" : returnPath.Trim();
    var sessionResult = await _api.CreateCheckoutSessionAsync(planCode.Trim(), effectiveReturnPath, ct);
    if (sessionResult.IsFailure)
    {
      return Result.Failure<SubscriptionPurchaseOutcome>(sessionResult.Error);
    }

    var checkoutUrl = sessionResult.Value.CheckoutUrl?.Trim();
    if (!Uri.TryCreate(checkoutUrl, UriKind.Absolute, out var uri)
        || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
    {
      return Result.Failure<SubscriptionPurchaseOutcome>(new Error(
        "subscriptions.invalid_checkout_url",
        "Não foi possível obter o endereço de pagamento no momento.",
        ErrorType.ExternalFailure));
    }

    _navigation.NavigateTo(uri.ToString(), forceLoad: true);
    var provider = string.IsNullOrWhiteSpace(sessionResult.Value.Provider)
      ? "stripe"
      : sessionResult.Value.Provider;

    return Result.Success(new SubscriptionPurchaseOutcome(
      SubscriptionPurchaseOutcomeKind.RedirectedToCheckout,
      provider));
  }

  /// <inheritdoc />
  public Task<Result<SubscriptionPurchaseOutcome>> RestoreSubscriptionAsync(CancellationToken ct) =>
    // Na Web não há recibo local em loja nativa; o serviço chamador realiza RefreshAsync no servidor.
    Task.FromResult(Result.Failure<SubscriptionPurchaseOutcome>(new Error(
      "subscriptions.restore_not_applicable",
      "A verificação será consultada diretamente na sua conta LITURG.",
      ErrorType.NotFound)));
}
