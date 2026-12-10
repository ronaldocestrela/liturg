using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.BillingPortal;

namespace Liturg.Modules.Subscriptions.Infrastructure.Providers.Stripe;

/// <summary>
/// Implementação Stripe da porta <see cref="IPaymentCustomerPortalGateway"/> encapsulando o SDK <c>Stripe.net</c> (ADR-0049 / ADR-0050).
/// </summary>
public sealed class StripePaymentCustomerPortalGateway(
  StripeClientFactory clientFactory,
  IOptionsMonitor<SubscriptionsOptions> optionsMonitor,
  ILogger<StripePaymentCustomerPortalGateway> logger) : IPaymentCustomerPortalGateway
{
  /// <inheritdoc />
  public async Task<Result<PaymentCustomerPortalSessionResult>> CreatePortalSessionAsync(
    CreateCustomerPortalSessionRequest request,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(request);

    if (request.Provider != SubscriptionProvider.Stripe)
    {
      return Result.Failure<PaymentCustomerPortalSessionResult>(SubscriptionErrors.InvalidProvider);
    }

    var options = optionsMonitor.CurrentValue;
    var webBaseUrlResult = StripePaymentCheckoutGateway.NormalizeWebPublicUrl(options.WebPublicUrl);
    if (webBaseUrlResult.IsFailure)
    {
      return Result.Failure<PaymentCustomerPortalSessionResult>(webBaseUrlResult.Error);
    }

    var clientResult = clientFactory.CreateClient();
    if (clientResult.IsFailure)
    {
      return Result.Failure<PaymentCustomerPortalSessionResult>(clientResult.Error);
    }

    RequestOptions? requestOptions = null;
    if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
    {
      var requestOptionsResult = clientFactory.CreateIdempotentRequestOptions(request.IdempotencyKey);
      if (requestOptionsResult.IsFailure)
      {
        return Result.Failure<PaymentCustomerPortalSessionResult>(requestOptionsResult.Error);
      }

      requestOptions = requestOptionsResult.Value;
    }

    var stripeClient = clientResult.Value;
    var stripeOptions = options.Stripe;
    var configurationId = string.IsNullOrWhiteSpace(stripeOptions.PortalConfigurationId)
      ? null
      : stripeOptions.PortalConfigurationId.Trim();

    try
    {
      var sessionOptions = new SessionCreateOptions
      {
        Customer = request.ExternalCustomerId.Value,
        ReturnUrl = $"{webBaseUrlResult.Value}{request.ReturnPath}",
        Configuration = configurationId
      };

      var sessionService = new SessionService(stripeClient);
      var session = await sessionService.CreateAsync(
        sessionOptions,
        requestOptions,
        cancellationToken);

      var portalUrlResult = BillingPortalUrl.Create(session.Url);
      if (portalUrlResult.IsFailure)
      {
        return Result.Failure<PaymentCustomerPortalSessionResult>(SubscriptionErrors.PortalCreationFailed);
      }

      return Result.Success(new PaymentCustomerPortalSessionResult(
        SubscriptionProvider.Stripe,
        portalUrlResult.Value));
    }
    catch (Exception ex) when (ex is StripeException or HttpRequestException or TaskCanceledException)
    {
      var safeMessage = StripeSecretRedactor.Redact(ex.Message);
      logger.LogWarning(
        "Falha ao criar sessão do Stripe Customer Portal para o cliente {ExternalCustomerId}: {ErrorMessage}",
        request.ExternalCustomerId.Value,
        safeMessage);
      return Result.Failure<PaymentCustomerPortalSessionResult>(SubscriptionErrors.PortalCreationFailed);
    }
  }
}
