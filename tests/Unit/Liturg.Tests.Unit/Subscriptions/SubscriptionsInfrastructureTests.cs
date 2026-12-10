using System.Net;
using System.Text;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.Modules.Subscriptions.Infrastructure.Providers;
using Liturg.Modules.Subscriptions.Infrastructure.Providers.Stripe;
using Liturg.SharedKernel;
using Microsoft.Extensions.Options;

namespace Liturg.Tests.Unit.Subscriptions;

/// <summary>
/// Testa a validação criptográfica de webhooks e o carregamento de configurações <c>.env</c> do módulo Subscriptions.
/// </summary>
public sealed class SubscriptionsInfrastructureTests
{
  private static readonly DateTimeOffset BaseNow = new(2026, 12, 8, 15, 0, 0, TimeSpan.Zero);

  [Fact]
  public async Task Stripe_webhook_verifier_accepts_valid_hmac_signature_and_parses_event()
  {
    const string secret = "whsec_test_secret_123";
    var userId = Guid.NewGuid();
    var periodEnd = BaseNow.AddDays(30).ToUnixTimeSeconds();
    var payload = $$"""
      {
        "id": "evt_123",
        "type": "customer.subscription.created",
        "data": {
          "object": {
            "id": "sub_stripe_01",
            "status": "active",
            "current_period_end": {{periodEnd}},
            "metadata": {
              "user_id": "{{userId}}",
              "plan_code": "liturg_mensal"
            }
          }
        }
      }
      """;

    var ts = BaseNow.ToUnixTimeSeconds();
    var sig = ConfiguredSubscriptionWebhookVerifier.ComputeHmacSha256Hex(secret, $"{ts}.{payload}");
    var headers = new Dictionary<string, string>
    {
      ["Stripe-Signature"] = $"t={ts},v1={sig}"
    };

    var verifier = CreateVerifier(new SubscriptionsOptions
    {
      Stripe = new StripeSubscriptionOptions { Enabled = true, WebhookSecret = secret }
    });

    var result = await verifier.VerifyAndParseAsync(SubscriptionProvider.Stripe, payload, headers);

    Assert.True(result.IsSuccess);
    Assert.Equal("evt_123", result.Value.ExternalEventId);
    Assert.Equal(SubscriptionWebhookEventKind.ActivatedOrRenewed, result.Value.Kind);
    Assert.Equal("sub_stripe_01", result.Value.ExternalSubscriptionId?.Value);
    Assert.Equal(userId, result.Value.UserId);
    Assert.Equal("liturg_mensal", result.Value.PlanCode?.Value);
  }

  [Fact]
  public async Task Stripe_webhook_verifier_rejects_tampered_payload_or_expired_timestamp()
  {
    const string secret = "whsec_test_secret_123";
    const string payload = """{"id":"evt_1","type":"charge.refunded","data":{"object":{"id":"sub_1"}}}""";

    var verifier = CreateVerifier(new SubscriptionsOptions
    {
      Stripe = new StripeSubscriptionOptions
      {
        Enabled = true,
        WebhookSecret = secret,
        WebhookToleranceSeconds = 300
      }
    });

    // Assinatura adulterada -> Unauthorized (401).
    var ts = BaseNow.ToUnixTimeSeconds();
    var badHeaders = new Dictionary<string, string>
    {
      ["Stripe-Signature"] = $"t={ts},v1=deadbeef"
    };
    var tampered = await verifier.VerifyAndParseAsync(SubscriptionProvider.Stripe, payload, badHeaders);
    Assert.True(tampered.IsFailure);
    Assert.Equal(ErrorType.Unauthorized, tampered.Error.ErrorType);

    // Timestamp expirado (> 300s) -> Unauthorized (401).
    var oldTs = BaseNow.AddMinutes(-10).ToUnixTimeSeconds();
    var oldSig = ConfiguredSubscriptionWebhookVerifier.ComputeHmacSha256Hex(secret, $"{oldTs}.{payload}");
    var expiredHeaders = new Dictionary<string, string>
    {
      ["Stripe-Signature"] = $"t={oldTs},v1={oldSig}"
    };
    var expired = await verifier.VerifyAndParseAsync(SubscriptionProvider.Stripe, payload, expiredHeaders);
    Assert.True(expired.IsFailure);
    Assert.Equal(ErrorType.Unauthorized, expired.Error.ErrorType);
  }

  [Fact]
  public async Task Webhook_verifier_returns_provider_unavailable_when_disabled()
  {
    var verifier = CreateVerifier(new SubscriptionsOptions());

    var result = await verifier.VerifyAndParseAsync(
      SubscriptionProvider.Stripe,
      "{}",
      new Dictionary<string, string>());

    Assert.True(result.IsFailure);
    Assert.Equal(SubscriptionErrors.ProviderUnavailable.Code, result.Error.Code);
  }

  [Fact]
  public void SubscriptionsDotEnv_parses_known_keys_and_ignores_comments_and_unknown_keys()
  {
    const string content = """
      # Comentário
      SUBSCRIPTIONS_STRIPE_ENABLED=true
      SUBSCRIPTIONS_STRIPE_SECRET_KEY="sk_test_123"
      export SUBSCRIPTIONS_STRIPE_WEBHOOK_SECRET='whsec_abc'
      SUBSCRIPTIONS_GOOGLE_PLAY_ENABLED=false
      UNRELATED_KEY=ignored
      """;

    var parsed = SubscriptionsDotEnvConfigurationExtensions.ParseToSubscriptionSettings(content);

    Assert.Equal("true", parsed["Subscriptions:Stripe:Enabled"]);
    Assert.Equal("sk_test_123", parsed["Subscriptions:Stripe:SecretKey"]);
    Assert.Equal("whsec_abc", parsed["Subscriptions:Stripe:WebhookSecret"]);
    Assert.Equal("false", parsed["Subscriptions:GooglePlay:Enabled"]);
    Assert.False(parsed.ContainsKey("UNRELATED_KEY"));
  }

  [Fact]
  public void SubscriptionsDotEnv_parses_extended_stripe_gateway_keys()
  {
    const string content = """
      SUBSCRIPTIONS_STRIPE_ENABLED=true
      SUBSCRIPTIONS_STRIPE_API_KEY="rk_test_demo"
      SUBSCRIPTIONS_STRIPE_WEBHOOK_TOLERANCE_SECONDS=180
      SUBSCRIPTIONS_STRIPE_PRICE_MONTHLY=price_mensal_01
      SUBSCRIPTIONS_STRIPE_PRICE_ANNUAL=price_anual_01
      SUBSCRIPTIONS_STRIPE_TRIAL_DAYS=7
      SUBSCRIPTIONS_STRIPE_ALLOW_PROMOTION_CODES=false
      SUBSCRIPTIONS_STRIPE_TAX_ENABLED=true
      SUBSCRIPTIONS_STRIPE_PORTAL_CONFIGURATION_ID=bpc_portal_01
      """;

    var parsed = SubscriptionsDotEnvConfigurationExtensions.ParseToSubscriptionSettings(content);

    Assert.Equal("true", parsed["Subscriptions:Stripe:Enabled"]);
    Assert.Equal("rk_test_demo", parsed["Subscriptions:Stripe:ApiKey"]);
    Assert.Equal("180", parsed["Subscriptions:Stripe:WebhookToleranceSeconds"]);
    Assert.Equal("price_mensal_01", parsed["Subscriptions:Stripe:PriceMonthly"]);
    Assert.Equal("price_anual_01", parsed["Subscriptions:Stripe:PriceAnnual"]);
    Assert.Equal("7", parsed["Subscriptions:Stripe:TrialDays"]);
    Assert.Equal("false", parsed["Subscriptions:Stripe:AllowPromotionCodes"]);
    Assert.Equal("true", parsed["Subscriptions:Stripe:TaxEnabled"]);
    Assert.Equal("bpc_portal_01", parsed["Subscriptions:Stripe:PortalConfigurationId"]);
  }

  [Fact]
  public void StripeSubscriptionOptions_prefers_api_key_over_legacy_secret_key_and_resolves_plan_prices()
  {
    var withBoth = new StripeSubscriptionOptions
    {
      ApiKey = "rk_test_preferida",
      SecretKey = "sk_test_legada",
      PriceMonthly = "price_m_env",
      PriceAnnual = "price_a_env",
      Plans =
      [
        new StripePlanCatalogItemOptions
        {
          PlanCode = "liturg_mensal",
          DisplayName = "Plano Mensal",
          BillingInterval = "month",
          AmountCents = 1490,
          Currency = "BRL"
        },
        new StripePlanCatalogItemOptions
        {
          PlanCode = "liturg_anual",
          DisplayName = "Plano Anual",
          BillingInterval = "year",
          AmountCents = 14900,
          Currency = "BRL"
        }
      ]
    };

    Assert.Equal("rk_test_preferida", withBoth.ResolveApiKey());
    Assert.Equal("2026-06-24.dahlia", withBoth.ApiVersion);
    Assert.Equal("price_m_env", withBoth.ResolvePlanPriceId(withBoth.Plans[0]));
    Assert.Equal("price_a_env", withBoth.ResolvePlanPriceId(withBoth.Plans[1]));

    var legacyOnly = new StripeSubscriptionOptions
    {
      SecretKey = "sk_test_legada"
    };
    Assert.Equal("sk_test_legada", legacyOnly.ResolveApiKey());
  }

  [Fact]
  public void StripeClientFactory_returns_provider_unavailable_when_disabled_or_missing_key()
  {
    var factory = new StripeClientFactory(
      new FakeHttpClientFactory(new StubHttpMessageHandler()),
      new StaticOptionsMonitor<SubscriptionsOptions>(new SubscriptionsOptions()));

    var disabled = factory.CreateClient();
    Assert.True(disabled.IsFailure);
    Assert.Equal(SubscriptionErrors.ProviderUnavailable.Code, disabled.Error.Code);
  }

  [Fact]
  public void StripeClientFactory_creates_client_and_idempotent_request_options_when_configured()
  {
    var options = new SubscriptionsOptions
    {
      Stripe = new StripeSubscriptionOptions
      {
        Enabled = true,
        ApiKey = "rk_test_demo",
        ApiBaseUrl = "https://stripe.local.test"
      }
    };

    var factory = new StripeClientFactory(
      new FakeHttpClientFactory(new StubHttpMessageHandler()),
      new StaticOptionsMonitor<SubscriptionsOptions>(options));

    var clientResult = factory.CreateClient();
    Assert.True(clientResult.IsSuccess);
    Assert.Equal("https://stripe.local.test", clientResult.Value.ApiBase);

    var requestOptionsResult = factory.CreateIdempotentRequestOptions("checkout:user-1:liturg_mensal");
    Assert.True(requestOptionsResult.IsSuccess);
    Assert.Equal("checkout:user-1:liturg_mensal", requestOptionsResult.Value.IdempotencyKey);

    var emptyKeyResult = factory.CreateIdempotentRequestOptions("   ");
    Assert.True(emptyKeyResult.IsFailure);
  }

  [Fact]
  public void StripeSecretRedactor_masks_all_stripe_secret_prefixes_without_altering_safe_text()
  {
    var fakeRkLive = "rk_" + "live_" + new string('A', 24);
    var fakeRkTest = "rk_" + "test_" + new string('B', 24);
    var fakeSkLive = "sk_" + "live_" + new string('C', 24);
    var fakeSkTest = "sk_" + "test_" + new string('D', 24);
    var fakeWhsec = "whsec_" + new string('E', 24);

    var raw = $"Erro Stripe com {fakeRkLive}, {fakeRkTest}, {fakeSkLive}, {fakeSkTest} e {fakeWhsec} para evt_123.";
    var redacted = StripeSecretRedactor.Redact(raw);

    Assert.DoesNotContain(fakeRkLive, redacted, StringComparison.Ordinal);
    Assert.DoesNotContain(fakeRkTest, redacted, StringComparison.Ordinal);
    Assert.DoesNotContain(fakeSkLive, redacted, StringComparison.Ordinal);
    Assert.DoesNotContain(fakeSkTest, redacted, StringComparison.Ordinal);
    Assert.DoesNotContain(fakeWhsec, redacted, StringComparison.Ordinal);
    Assert.Contains("evt_123", redacted, StringComparison.Ordinal);
    Assert.Contains(StripeSecretRedactor.RedactedPlaceholder, redacted, StringComparison.Ordinal);
  }

  [Fact]
  public async Task Stripe_receipt_verifier_uses_api_key_and_sends_pinned_api_version_header()
  {
    var periodEnd = BaseNow.AddDays(30).ToUnixTimeSeconds();
    var handler = new StubHttpMessageHandler(
      $$"""
      {
        "id": "sub_rak_01",
        "status": "active",
        "current_period_end": {{periodEnd}},
        "metadata": { "plan_code": "liturg_mensal" }
      }
      """);

    var verifier = new ConfiguredSubscriptionReceiptVerifier(
      new FakeHttpClientFactory(handler),
      new StaticOptionsMonitor<SubscriptionsOptions>(new SubscriptionsOptions
      {
        Stripe = new StripeSubscriptionOptions
        {
          Enabled = true,
          ApiKey = "rk_test_demo",
          ApiBaseUrl = "https://stripe.local.test"
        }
      }));

    var token = ReceiptToken.Create("sub_rak_01").Value;
    var result = await verifier.VerifyAsync(SubscriptionProvider.Stripe, token, null);

    Assert.True(result.IsSuccess);
    Assert.NotNull(handler.LastRequest);
    Assert.Equal("Bearer", handler.LastRequest.Headers.Authorization?.Scheme);
    Assert.Equal("rk_test_demo", handler.LastRequest.Headers.Authorization?.Parameter);
    Assert.True(handler.LastRequest.Headers.TryGetValues("Stripe-Version", out var versions));
    Assert.Contains("2026-06-24.dahlia", versions);
  }

  [Fact]
  public async Task Stripe_receipt_verifier_reads_dahlia_item_period_end_customer_and_ownership_for_checkout_session()
  {
    var userId = Guid.NewGuid();
    var periodEnd = BaseNow.AddDays(30).ToUnixTimeSeconds();
    var handler = new StubHttpMessageHandler(
      $$"""
      {
        "id": "cs_test_dahlia_01",
        "mode": "subscription",
        "payment_status": "paid",
        "customer": "cus_dahlia_01",
        "client_reference_id": "{{userId}}",
        "metadata": { "plan_code": "liturg_anual" },
        "subscription": {
          "id": "sub_dahlia_01",
          "status": "active",
          "items": {
            "data": [
              {
                "current_period_end": {{periodEnd}}
              }
            ]
          }
        }
      }
      """);

    var verifier = new ConfiguredSubscriptionReceiptVerifier(
      new FakeHttpClientFactory(handler),
      new StaticOptionsMonitor<SubscriptionsOptions>(new SubscriptionsOptions
      {
        Stripe = new StripeSubscriptionOptions
        {
          Enabled = true,
          ApiKey = "rk_test_demo",
          ApiBaseUrl = "https://stripe.local.test"
        }
      }));

    var result = await verifier.VerifyAsync(
      SubscriptionProvider.Stripe,
      ReceiptToken.Create("cs_test_dahlia_01").Value,
      null);

    Assert.True(result.IsSuccess);
    Assert.Equal("sub_dahlia_01", result.Value.ExternalSubscriptionId.Value);
    Assert.Equal("liturg_anual", result.Value.PlanCode.Value);
    Assert.Equal(SubscriptionStatus.Active, result.Value.Status);
    Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(periodEnd), result.Value.CurrentPeriodEndUtc);
    Assert.Equal("cus_dahlia_01", result.Value.ExternalCustomerId?.Value);
    Assert.Equal(userId, result.Value.ExpectedUserId);
  }

  [Theory]
  [InlineData("payment", "paid", "subscriptions.receipt_verification_failed")]
  [InlineData("subscription", "unpaid", "subscriptions.checkout_payment_not_completed")]
  public async Task Stripe_receipt_verifier_rejects_non_subscription_mode_or_unpaid_checkout_session(
    string mode,
    string paymentStatus,
    string expectedErrorCode)
  {
    var periodEnd = BaseNow.AddDays(30).ToUnixTimeSeconds();
    var handler = new StubHttpMessageHandler(
      $$"""
      {
        "id": "cs_test_invalid",
        "mode": "{{mode}}",
        "payment_status": "{{paymentStatus}}",
        "subscription": {
          "id": "sub_1",
          "status": "active",
          "items": { "data": [ { "current_period_end": {{periodEnd}} } ] }
        }
      }
      """);

    var verifier = new ConfiguredSubscriptionReceiptVerifier(
      new FakeHttpClientFactory(handler),
      new StaticOptionsMonitor<SubscriptionsOptions>(new SubscriptionsOptions
      {
        Stripe = new StripeSubscriptionOptions
        {
          Enabled = true,
          ApiKey = "rk_test_demo",
          ApiBaseUrl = "https://stripe.local.test"
        }
      }));

    var result = await verifier.VerifyAsync(
      SubscriptionProvider.Stripe,
      ReceiptToken.Create("cs_test_invalid").Value,
      null);

    Assert.True(result.IsFailure);
    Assert.Equal(expectedErrorCode, result.Error.Code);
  }

  [Fact]
  public async Task Stripe_receipt_verifier_accepts_no_payment_required_for_trial_checkout_session()
  {
    var periodEnd = BaseNow.AddDays(7).ToUnixTimeSeconds();
    var handler = new StubHttpMessageHandler(
      $$"""
      {
        "id": "cs_test_trial",
        "mode": "subscription",
        "payment_status": "no_payment_required",
        "customer": "cus_trial_01",
        "subscription": {
          "id": "sub_trial_01",
          "status": "trialing",
          "items": { "data": [ { "current_period_end": {{periodEnd}} } ] },
          "metadata": { "plan_code": "liturg_mensal" }
        }
      }
      """);

    var verifier = new ConfiguredSubscriptionReceiptVerifier(
      new FakeHttpClientFactory(handler),
      new StaticOptionsMonitor<SubscriptionsOptions>(new SubscriptionsOptions
      {
        Stripe = new StripeSubscriptionOptions
        {
          Enabled = true,
          ApiKey = "rk_test_demo",
          ApiBaseUrl = "https://stripe.local.test"
        }
      }));

    var result = await verifier.VerifyAsync(
      SubscriptionProvider.Stripe,
      ReceiptToken.Create("cs_test_trial").Value,
      null);

    Assert.True(result.IsSuccess);
    Assert.Equal(SubscriptionStatus.Active, result.Value.Status);
    Assert.Equal("cus_trial_01", result.Value.ExternalCustomerId?.Value);
  }

  [Fact]
  public void SubscriptionsDotEnv_maps_web_public_url_to_subscriptions_options()
  {
    var parsed = SubscriptionsDotEnvConfigurationExtensions.ParseToSubscriptionSettings(
      "WEB_PUBLIC_URL=https://liturg.app");

    Assert.Equal("https://liturg.app", parsed["Subscriptions:WebPublicUrl"]);
  }

  [Fact]
  public async Task Stripe_portal_gateway_sends_customer_return_url_configuration_and_idempotency_key()
  {
    string? capturedForm = null;
    string? capturedIdempotency = null;
    Uri? capturedUri = null;

    var handler = new CapturingPortalHttpHandler(async (req, ct) =>
    {
      capturedUri = req.RequestUri;
      capturedIdempotency = req.Headers.TryGetValues("Idempotency-Key", out var vals)
        ? vals.FirstOrDefault()
        : null;
      capturedForm = req.Content is null ? null : await req.Content.ReadAsStringAsync(ct);

      return new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent(
          """{"id":"bps_test_001","object":"billing_portal.session","url":"https://billing.stripe.com/p/session/test_live_123"}""",
          Encoding.UTF8,
          "application/json")
      };
    });

    var options = new StaticOptionsMonitor<SubscriptionsOptions>(new SubscriptionsOptions
    {
      WebPublicUrl = "https://liturg.app/",
      Stripe = new StripeSubscriptionOptions
      {
        Enabled = true,
        ApiKey = "rk_test_portal_demo",
        ApiBaseUrl = "https://stripe.local.test",
        PortalConfigurationId = "bpc_test_config_01"
      }
    });

    var factory = new Liturg.Modules.Subscriptions.Infrastructure.Providers.Stripe.StripeClientFactory(
      new FakeHttpClientFactory(handler),
      options);
    var gateway = new Liturg.Modules.Subscriptions.Infrastructure.Providers.Stripe.StripePaymentCustomerPortalGateway(
      factory,
      options,
      Microsoft.Extensions.Logging.Abstractions.NullLogger<Liturg.Modules.Subscriptions.Infrastructure.Providers.Stripe.StripePaymentCustomerPortalGateway>.Instance);

    var result = await gateway.CreatePortalSessionAsync(new CreateCustomerPortalSessionRequest(
      SubscriptionProvider.Stripe,
      ExternalCustomerId.Create("cus_portal_900").Value,
      "/conta",
      "portal:user1:/conta:42"));

    Assert.True(result.IsSuccess);
    Assert.Equal("https://billing.stripe.com/p/session/test_live_123", result.Value.PortalUrl.Value);
    Assert.NotNull(capturedUri);
    Assert.EndsWith("/v1/billing_portal/sessions", capturedUri!.AbsolutePath, StringComparison.Ordinal);
    Assert.Equal("portal:user1:/conta:42", capturedIdempotency);
    Assert.NotNull(capturedForm);
    Assert.Contains("customer=cus_portal_900", capturedForm!, StringComparison.Ordinal);
    Assert.Contains("return_url=https%3A%2F%2Fliturg.app%2Fconta", capturedForm!, StringComparison.Ordinal);
    Assert.Contains("configuration=bpc_test_config_01", capturedForm!, StringComparison.Ordinal);
  }

  [Fact]
  public async Task Stripe_portal_gateway_returns_predictable_failure_on_stripe_error()
  {
    var handler = new CapturingPortalHttpHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
    {
      Content = new StringContent(
        """{"error":{"message":"No such customer: cus_missing","type":"invalid_request_error"}}""",
        Encoding.UTF8,
        "application/json")
    }));

    var options = new StaticOptionsMonitor<SubscriptionsOptions>(new SubscriptionsOptions
    {
      WebPublicUrl = "https://liturg.app",
      Stripe = new StripeSubscriptionOptions
      {
        Enabled = true,
        ApiKey = "rk_test_portal_demo",
        ApiBaseUrl = "https://stripe.local.test"
      }
    });

    var factory = new Liturg.Modules.Subscriptions.Infrastructure.Providers.Stripe.StripeClientFactory(
      new FakeHttpClientFactory(handler),
      options);
    var gateway = new Liturg.Modules.Subscriptions.Infrastructure.Providers.Stripe.StripePaymentCustomerPortalGateway(
      factory,
      options,
      Microsoft.Extensions.Logging.Abstractions.NullLogger<Liturg.Modules.Subscriptions.Infrastructure.Providers.Stripe.StripePaymentCustomerPortalGateway>.Instance);

    var result = await gateway.CreatePortalSessionAsync(new CreateCustomerPortalSessionRequest(
      SubscriptionProvider.Stripe,
      ExternalCustomerId.Create("cus_missing").Value,
      "/conta",
      "portal:user1:/conta:43"));

    Assert.True(result.IsFailure);
    Assert.Equal(SubscriptionErrors.PortalCreationFailed.Code, result.Error.Code);
  }

  private sealed class CapturingPortalHttpHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(
      HttpRequestMessage request,
      CancellationToken cancellationToken) => responder(request, cancellationToken);
  }

  private static ConfiguredSubscriptionWebhookVerifier CreateVerifier(SubscriptionsOptions options) =>
    new(new StaticOptionsMonitor<SubscriptionsOptions>(options), new FixedClock(BaseNow));

  private sealed class FakeHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
  {
    public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
  }

  private sealed class StubHttpMessageHandler(string responseBody = "{}") : HttpMessageHandler
  {
    public HttpRequestMessage? LastRequest { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(
      HttpRequestMessage request,
      CancellationToken cancellationToken)
    {
      LastRequest = request;
      return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent(responseBody, Encoding.UTF8, "application/json")
      });
    }
  }

  private sealed class FixedClock(DateTimeOffset now) : TimeProvider
  {
    public override DateTimeOffset GetUtcNow() => now;
  }

  private sealed class StaticOptionsMonitor<T>(T value) : IOptionsMonitor<T>
  {
    public T CurrentValue => value;
    public T Get(string? name) => value;
    public IDisposable? OnChange(Action<T, string?> listener) => null;
  }
}
