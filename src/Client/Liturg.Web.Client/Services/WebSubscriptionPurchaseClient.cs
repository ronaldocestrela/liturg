using Liturg.Client.Shared.Abstractions;
using Liturg.SharedKernel;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;

namespace Liturg.Web.Client.Services;

/// <summary>
/// Integração Web/PWA para contratação de assinatura via checkout externo configurado em
/// <c>Subscriptions:WebCheckoutUrl</c> (ex.: Stripe Payment Link / Checkout) com sincronização
/// automática do <c>session_id</c> no retorno (ADR-0034 / ADR-0039).
/// </summary>
public sealed class WebSubscriptionPurchaseClient : ISubscriptionPurchaseClient
{
  private readonly NavigationManager _navigation;
  private readonly string? _checkoutUrl;

  /// <summary>
  /// Inicializa o cliente de assinatura Web com a configuração pública do host.
  /// </summary>
  /// <param name="navigation">Gerenciador de navegação Blazor para redirecionamento ao checkout.</param>
  /// <param name="configuration">Configuração contendo <c>Subscriptions:WebCheckoutUrl</c>.</param>
  public WebSubscriptionPurchaseClient(NavigationManager navigation, IConfiguration configuration)
  {
    _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
    ArgumentNullException.ThrowIfNull(configuration);
    var configured = configuration["Subscriptions:WebCheckoutUrl"]?.Trim();
    _checkoutUrl = Uri.TryCreate(configured, UriKind.Absolute, out var uri)
      && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
        ? uri.ToString()
        : null;
  }

  /// <inheritdoc />
  public bool IsSupported => !string.IsNullOrWhiteSpace(_checkoutUrl);

  /// <inheritdoc />
  public Task<Result<SubscriptionPurchaseOutcome>> StartSubscriptionAsync(CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(_checkoutUrl))
    {
      return Task.FromResult(Result.Failure<SubscriptionPurchaseOutcome>(new Error(
        "subscriptions.web_checkout_unavailable",
        "O checkout web ainda não está disponível neste ambiente. Tente novamente mais tarde.",
        ErrorType.ExternalFailure)));
    }

    _navigation.NavigateTo(_checkoutUrl, forceLoad: true);
    return Task.FromResult(Result.Success(new SubscriptionPurchaseOutcome(
      SubscriptionPurchaseOutcomeKind.RedirectedToCheckout,
      "stripe")));
  }

  /// <inheritdoc />
  public Task<Result<SubscriptionPurchaseOutcome>> RestoreSubscriptionAsync(CancellationToken ct) =>
    // Na Web não há recibo local em loja nativa; o serviço chamador realiza RefreshAsync no servidor.
    Task.FromResult(Result.Failure<SubscriptionPurchaseOutcome>(new Error(
      "subscriptions.restore_not_applicable",
      "A verificação será consultada diretamente na sua conta LITURG.",
      ErrorType.NotFound)));
}
