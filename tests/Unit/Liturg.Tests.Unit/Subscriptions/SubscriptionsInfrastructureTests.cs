using Liturg.Modules.Subscriptions.Domain;
using Liturg.Modules.Subscriptions.Infrastructure.Providers;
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

  private static ConfiguredSubscriptionWebhookVerifier CreateVerifier(SubscriptionsOptions options) =>
    new(new StaticOptionsMonitor<SubscriptionsOptions>(options), new FixedClock(BaseNow));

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
