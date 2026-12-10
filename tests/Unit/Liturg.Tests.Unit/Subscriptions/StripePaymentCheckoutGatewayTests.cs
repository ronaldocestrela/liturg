using System.Net;
using System.Text;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.Modules.Subscriptions.Infrastructure.Providers;
using Liturg.Modules.Subscriptions.Infrastructure.Providers.Stripe;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Liturg.Tests.Unit.Subscriptions;

/// <summary>
/// Testa o contrato HTTP do <see cref="StripePaymentCheckoutGateway"/> (Dynamic Payment Methods, metadados, cliente e idempotência).
/// </summary>
public sealed class StripePaymentCheckoutGatewayTests
{
  [Fact]
  public async Task CreateSubscriptionCheckoutAsync_creates_customer_and_session_without_payment_method_types()
  {
    var userId = Guid.NewGuid();
    var handler = new RecordingStripeHandler(request =>
    {
      if (request.RequestUri!.AbsolutePath.EndsWith("/v1/customers", StringComparison.Ordinal))
      {
        return (HttpStatusCode.OK, """{"id":"cus_new_123","object":"customer"}""");
      }

      if (request.RequestUri.AbsolutePath.EndsWith("/v1/checkout/sessions", StringComparison.Ordinal))
      {
        return (HttpStatusCode.OK, """{"id":"cs_test_999","object":"checkout.session","url":"https://checkout.stripe.com/c/pay/cs_test_999"}""");
      }

      return (HttpStatusCode.NotFound, """{"error":{"message":"not found"}}""");
    });

    var options = new SubscriptionsOptions
    {
      WebPublicUrl = "https://liturg.app/",
      Stripe = new StripeSubscriptionOptions
      {
        Enabled = true,
        ApiKey = "rk_test_unit_key",
        ApiBaseUrl = "https://stripe.local.test",
        AllowPromotionCodes = true,
        TaxEnabled = true
      }
    };

    var gateway = BuildGateway(handler, options);
    var request = new CreateSubscriptionCheckoutRequest(
      SubscriptionProvider.Stripe,
      userId,
      "fiel@liturg.app",
      ExistingExternalCustomerId: null,
      PlanCode.Create("liturg_anual").Value,
      "price_anual_brl",
      TrialDays: 7,
      ReturnPath: "/assistente",
      IdempotencyKey: "checkout:test:key:1");

    var result = await gateway.CreateSubscriptionCheckoutAsync(request);

    Assert.True(result.IsSuccess);
    Assert.Equal("cs_test_999", result.Value.SessionId);
    Assert.Equal("https://checkout.stripe.com/c/pay/cs_test_999", result.Value.CheckoutUrl.Value);
    Assert.Equal("cus_new_123", result.Value.ExternalCustomerId.Value);

    Assert.Equal(2, handler.Calls.Count);

    var customerCall = handler.Calls[0];
    Assert.EndsWith("/v1/customers", customerCall.Path, StringComparison.Ordinal);
    Assert.Contains("email=fiel%40liturg.app", customerCall.Body, StringComparison.Ordinal);
    Assert.Contains($"metadata[user_id]={userId:D}", Uri.UnescapeDataString(customerCall.Body), StringComparison.Ordinal);
    Assert.Equal($"customer:{userId:N}", customerCall.IdempotencyKey);

    var sessionCall = handler.Calls[1];
    Assert.EndsWith("/v1/checkout/sessions", sessionCall.Path, StringComparison.Ordinal);
    var decodedBody = Uri.UnescapeDataString(sessionCall.Body);

    // Contrato crítico (ADR-0050): payment_method_types NUNCA deve ser enviado no payload à Stripe.
    Assert.DoesNotContain("payment_method_types", decodedBody, StringComparison.OrdinalIgnoreCase);

    Assert.Contains("mode=subscription", decodedBody, StringComparison.Ordinal);
    Assert.Contains("customer=cus_new_123", decodedBody, StringComparison.Ordinal);
    Assert.Contains($"client_reference_id={userId:D}", decodedBody, StringComparison.Ordinal);
    Assert.Contains("line_items[0][price]=price_anual_brl", decodedBody, StringComparison.Ordinal);
    Assert.Contains("line_items[0][quantity]=1", decodedBody, StringComparison.Ordinal);
    Assert.Contains($"metadata[user_id]={userId:D}", decodedBody, StringComparison.Ordinal);
    Assert.Contains("metadata[plan_code]=liturg_anual", decodedBody, StringComparison.Ordinal);
    Assert.Contains($"subscription_data[metadata][user_id]={userId:D}", decodedBody, StringComparison.Ordinal);
    Assert.Contains("subscription_data[metadata][plan_code]=liturg_anual", decodedBody, StringComparison.Ordinal);
    Assert.Contains("subscription_data[trial_period_days]=7", decodedBody, StringComparison.Ordinal);
    Assert.Contains("allow_promotion_codes=true", decodedBody, StringComparison.Ordinal);
    Assert.Contains("automatic_tax[enabled]=true", decodedBody, StringComparison.Ordinal);
    Assert.Contains("success_url=https://liturg.app/assistente?session_id={CHECKOUT_SESSION_ID}", decodedBody, StringComparison.Ordinal);
    Assert.Contains("cancel_url=https://liturg.app/assistente?checkout=canceled", decodedBody, StringComparison.Ordinal);
    Assert.Equal("checkout:test:key:1", sessionCall.IdempotencyKey);
  }

  [Fact]
  public async Task CreateSubscriptionCheckoutAsync_reuses_existing_customer_without_creating_duplicate()
  {
    var handler = new RecordingStripeHandler(_ =>
      (HttpStatusCode.OK, """{"id":"cs_test_reuse","object":"checkout.session","url":"https://checkout.stripe.com/c/pay/cs_test_reuse"}"""));

    var options = new SubscriptionsOptions
    {
      WebPublicUrl = "http://localhost:5148",
      Stripe = new StripeSubscriptionOptions
      {
        Enabled = true,
        ApiKey = "rk_test_unit_key",
        ApiBaseUrl = "https://stripe.local.test",
        AllowPromotionCodes = false,
        TaxEnabled = false
      }
    };

    var gateway = BuildGateway(handler, options);
    var request = new CreateSubscriptionCheckoutRequest(
      SubscriptionProvider.Stripe,
      Guid.NewGuid(),
      "fiel@liturg.app",
      ExistingExternalCustomerId: ExternalCustomerId.Create("cus_existing_42").Value,
      PlanCode.Create("liturg_mensal").Value,
      "price_mensal_brl",
      TrialDays: 0,
      ReturnPath: "/conta",
      IdempotencyKey: "checkout:reuse:1");

    var result = await gateway.CreateSubscriptionCheckoutAsync(request);

    Assert.True(result.IsSuccess);
    Assert.Single(handler.Calls);
    Assert.EndsWith("/v1/checkout/sessions", handler.Calls[0].Path, StringComparison.Ordinal);

    var decodedBody = Uri.UnescapeDataString(handler.Calls[0].Body);
    Assert.DoesNotContain("payment_method_types", decodedBody, StringComparison.OrdinalIgnoreCase);
    Assert.DoesNotContain("trial_period_days", decodedBody, StringComparison.OrdinalIgnoreCase);
    Assert.DoesNotContain("automatic_tax", decodedBody, StringComparison.OrdinalIgnoreCase);
    Assert.Contains("customer=cus_existing_42", decodedBody, StringComparison.Ordinal);
    Assert.Contains("success_url=http://localhost:5148/conta?session_id={CHECKOUT_SESSION_ID}", decodedBody, StringComparison.Ordinal);
  }

  [Fact]
  public async Task CreateSubscriptionCheckoutAsync_returns_failure_when_web_public_url_is_missing_or_stripe_fails()
  {
    var handler = new RecordingStripeHandler(_ =>
      (HttpStatusCode.BadGateway, """{"error":{"message":"upstream error with rk_test_secret_leak"}}"""));

    var missingUrlGateway = BuildGateway(handler, new SubscriptionsOptions
    {
      WebPublicUrl = "",
      Stripe = new StripeSubscriptionOptions { Enabled = true, ApiKey = "rk_test_unit_key" }
    });

    var request = new CreateSubscriptionCheckoutRequest(
      SubscriptionProvider.Stripe,
      Guid.NewGuid(),
      "fiel@liturg.app",
      ExternalCustomerId.Create("cus_1").Value,
      PlanCode.Create("liturg_mensal").Value,
      "price_mensal",
      0,
      "/assistente",
      "checkout:fail:1");

    var missingUrlResult = await missingUrlGateway.CreateSubscriptionCheckoutAsync(request);
    Assert.True(missingUrlResult.IsFailure);
    Assert.Equal(SubscriptionErrors.WebPublicUrlNotConfigured.Code, missingUrlResult.Error.Code);

    var failingGateway = BuildGateway(handler, new SubscriptionsOptions
    {
      WebPublicUrl = "https://liturg.app",
      Stripe = new StripeSubscriptionOptions
      {
        Enabled = true,
        ApiKey = "rk_test_unit_key",
        ApiBaseUrl = "https://stripe.local.test"
      }
    });

    var stripeFailure = await failingGateway.CreateSubscriptionCheckoutAsync(request);
    Assert.True(stripeFailure.IsFailure);
    Assert.Equal(SubscriptionErrors.CheckoutCreationFailed.Code, stripeFailure.Error.Code);
    Assert.DoesNotContain("rk_test_", stripeFailure.Error.Message, StringComparison.Ordinal);
  }

  private static StripePaymentCheckoutGateway BuildGateway(
    HttpMessageHandler handler,
    SubscriptionsOptions options)
  {
    var monitor = new StaticOptionsMonitor<SubscriptionsOptions>(options);
    var factory = new StripeClientFactory(new FakeHttpClientFactory(handler), monitor);
    return new StripePaymentCheckoutGateway(factory, monitor, NullLogger<StripePaymentCheckoutGateway>.Instance);
  }

  private sealed record RecordedStripeCall(string Path, string Body, string? IdempotencyKey);

  private sealed class RecordingStripeHandler(
    Func<HttpRequestMessage, (HttpStatusCode Status, string Body)> responder) : HttpMessageHandler
  {
    public List<RecordedStripeCall> Calls { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(
      HttpRequestMessage request,
      CancellationToken cancellationToken)
    {
      var body = request.Content is null
        ? string.Empty
        : await request.Content.ReadAsStringAsync(cancellationToken);

      request.Headers.TryGetValues("Idempotency-Key", out var idemValues);
      Calls.Add(new RecordedStripeCall(
        request.RequestUri?.AbsolutePath ?? string.Empty,
        body,
        idemValues?.FirstOrDefault()));

      var (status, responseBody) = responder(request);
      return new HttpResponseMessage(status)
      {
        Content = new StringContent(responseBody, Encoding.UTF8, "application/json")
      };
    }
  }

  private sealed class FakeHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
  {
    public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
  }

  private sealed class StaticOptionsMonitor<T>(T value) : IOptionsMonitor<T>
  {
    public T CurrentValue => value;
    public T Get(string? name) => value;
    public IDisposable? OnChange(Action<T, string?> listener) => null;
  }
}
