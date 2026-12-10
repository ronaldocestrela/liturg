using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;

namespace Liturg.Modules.Subscriptions.Infrastructure.Providers.Stripe;

/// <summary>
/// Implementação Stripe da porta <see cref="IPaymentCheckoutGateway"/> encapsulando o SDK <c>Stripe.net</c> (ADR-0049 / ADR-0050).
/// </summary>
public sealed class StripePaymentCheckoutGateway(
  StripeClientFactory clientFactory,
  IOptionsMonitor<SubscriptionsOptions> optionsMonitor,
  ILogger<StripePaymentCheckoutGateway> logger) : IPaymentCheckoutGateway
{
  /// <inheritdoc />
  public async Task<Result<PaymentCheckoutSessionResult>> CreateSubscriptionCheckoutAsync(
    CreateSubscriptionCheckoutRequest request,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(request);

    if (request.Provider != SubscriptionProvider.Stripe)
    {
      return Result.Failure<PaymentCheckoutSessionResult>(SubscriptionErrors.InvalidProvider);
    }

    var options = optionsMonitor.CurrentValue;
    var webBaseUrlResult = NormalizeWebPublicUrl(options.WebPublicUrl);
    if (webBaseUrlResult.IsFailure)
    {
      return Result.Failure<PaymentCheckoutSessionResult>(webBaseUrlResult.Error);
    }

    var clientResult = clientFactory.CreateClient();
    if (clientResult.IsFailure)
    {
      return Result.Failure<PaymentCheckoutSessionResult>(clientResult.Error);
    }

    var requestOptionsResult = clientFactory.CreateIdempotentRequestOptions(request.IdempotencyKey);
    if (requestOptionsResult.IsFailure)
    {
      return Result.Failure<PaymentCheckoutSessionResult>(requestOptionsResult.Error);
    }

    var stripeClient = clientResult.Value;
    var stripeOptions = options.Stripe;

    try
    {
      var customerIdResult = await EnsureStripeCustomerAsync(
        stripeClient,
        request,
        cancellationToken);

      if (customerIdResult.IsFailure)
      {
        return Result.Failure<PaymentCheckoutSessionResult>(customerIdResult.Error);
      }

      var externalCustomerId = customerIdResult.Value;
      var userIdText = request.UserId.ToString("D");
      var baseUrl = webBaseUrlResult.Value;

      var sessionOptions = new SessionCreateOptions
      {
        Mode = "subscription",
        // Dynamic Payment Methods obrigatório (ADR-0050): nunca definir PaymentMethodTypes.
        Customer = externalCustomerId.Value,
        ClientReferenceId = userIdText,
        LineItems =
        [
          new SessionLineItemOptions
          {
            Price = request.ProviderPriceId,
            Quantity = 1
          }
        ],
        Metadata = new Dictionary<string, string>
        {
          ["user_id"] = userIdText,
          ["plan_code"] = request.PlanCode.Value
        },
        SubscriptionData = new SessionSubscriptionDataOptions
        {
          Metadata = new Dictionary<string, string>
          {
            ["user_id"] = userIdText,
            ["plan_code"] = request.PlanCode.Value
          },
          TrialPeriodDays = request.TrialDays > 0 ? request.TrialDays : null
        },
        AllowPromotionCodes = stripeOptions.AllowPromotionCodes,
        AutomaticTax = stripeOptions.TaxEnabled
          ? new SessionAutomaticTaxOptions { Enabled = true }
          : null,
        SuccessUrl = $"{baseUrl}{request.ReturnPath}?session_id={{CHECKOUT_SESSION_ID}}",
        CancelUrl = $"{baseUrl}{request.ReturnPath}?checkout=canceled"
      };

      var sessionService = new SessionService(stripeClient);
      var session = await sessionService.CreateAsync(
        sessionOptions,
        requestOptionsResult.Value,
        cancellationToken);

      if (string.IsNullOrWhiteSpace(session.Id))
      {
        return Result.Failure<PaymentCheckoutSessionResult>(SubscriptionErrors.CheckoutCreationFailed);
      }

      var urlResult = CheckoutSessionUrl.Create(session.Url);
      if (urlResult.IsFailure)
      {
        return Result.Failure<PaymentCheckoutSessionResult>(SubscriptionErrors.CheckoutCreationFailed);
      }

      return Result.Success(new PaymentCheckoutSessionResult(
        SubscriptionProvider.Stripe,
        session.Id,
        urlResult.Value,
        externalCustomerId));
    }
    catch (Exception ex) when (ex is StripeException or HttpRequestException or TaskCanceledException)
    {
      var safeMessage = StripeSecretRedactor.Redact(ex.Message);
      logger.LogWarning(
        "Falha ao criar sessão de checkout na Stripe para o usuário {UserId}: {ErrorMessage}",
        request.UserId,
        safeMessage);
      return Result.Failure<PaymentCheckoutSessionResult>(SubscriptionErrors.CheckoutCreationFailed);
    }
  }

  private async Task<Result<ExternalCustomerId>> EnsureStripeCustomerAsync(
    IStripeClient stripeClient,
    CreateSubscriptionCheckoutRequest request,
    CancellationToken cancellationToken)
  {
    if (request.ExistingExternalCustomerId.HasValue)
    {
      return Result.Success(request.ExistingExternalCustomerId.Value);
    }

    var customerIdempotency = clientFactory.CreateIdempotentRequestOptions($"customer:{request.UserId:N}");
    if (customerIdempotency.IsFailure)
    {
      return Result.Failure<ExternalCustomerId>(customerIdempotency.Error);
    }

    var customerService = new CustomerService(stripeClient);
    var customer = await customerService.CreateAsync(
      new CustomerCreateOptions
      {
        Email = request.CustomerEmail,
        Metadata = new Dictionary<string, string>
        {
          ["user_id"] = request.UserId.ToString("D")
        }
      },
      customerIdempotency.Value,
      cancellationToken);

    var idResult = ExternalCustomerId.Create(customer.Id);
    return idResult.IsSuccess
      ? idResult
      : Result.Failure<ExternalCustomerId>(SubscriptionErrors.CheckoutCreationFailed);
  }

  internal static Result<string> NormalizeWebPublicUrl(string? rawUrl)
  {
    if (string.IsNullOrWhiteSpace(rawUrl))
    {
      return Result.Failure<string>(SubscriptionErrors.WebPublicUrlNotConfigured);
    }

    var trimmed = rawUrl.Trim().TrimEnd('/');
    if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
    {
      return Result.Failure<string>(SubscriptionErrors.WebPublicUrlNotConfigured);
    }

    var isHttps = string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
    var isLocalHttp = string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
      && (uri.IsLoopback || string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase));

    if (!isHttps && !isLocalHttp)
    {
      return Result.Failure<string>(SubscriptionErrors.WebPublicUrlNotConfigured);
    }

    return Result.Success(trimmed);
  }
}
