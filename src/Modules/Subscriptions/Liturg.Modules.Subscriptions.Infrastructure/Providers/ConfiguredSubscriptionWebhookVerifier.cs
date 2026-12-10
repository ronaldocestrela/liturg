using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.Modules.Subscriptions.Infrastructure.Providers.Stripe;
using Liturg.SharedKernel;
using Microsoft.Extensions.Options;

namespace Liturg.Modules.Subscriptions.Infrastructure.Providers;

/// <summary>
/// Validador criptográfico e interpretador de webhooks de assinatura para Stripe, Google Play e Apple App Store (ADR-0034).
/// </summary>
public sealed class ConfiguredSubscriptionWebhookVerifier(
  IOptionsMonitor<SubscriptionsOptions> optionsMonitor,
  TimeProvider timeProvider) : ISubscriptionWebhookVerifier
{
  /// <inheritdoc />
  public Task<Result<SubscriptionWebhookNotification>> VerifyAndParseAsync(
    SubscriptionProvider provider,
    string rawPayload,
    IReadOnlyDictionary<string, string> headers,
    CancellationToken cancellationToken = default)
  {
    var options = optionsMonitor.CurrentValue;

    var result = provider switch
    {
      SubscriptionProvider.Stripe => VerifyAndParseStripe(options.Stripe, rawPayload, headers),
      SubscriptionProvider.GooglePlay => VerifyAndParseHmacProvider(
        SubscriptionProvider.GooglePlay,
        options.GooglePlay.Enabled,
        options.GooglePlay.WebhookSecret,
        "X-Liturg-Webhook-Signature",
        rawPayload,
        headers),
      SubscriptionProvider.AppleAppStore => VerifyAndParseHmacProvider(
        SubscriptionProvider.AppleAppStore,
        options.AppleAppStore.Enabled,
        options.AppleAppStore.WebhookSecret,
        "X-Liturg-Webhook-Signature",
        rawPayload,
        headers),
      _ => Result.Failure<SubscriptionWebhookNotification>(SubscriptionErrors.InvalidProvider)
    };

    return Task.FromResult(result);
  }

  /// <summary>
  /// Calcula a assinatura HMAC-SHA256 no formato hexadecimal minúsculo esperada para um payload.
  /// </summary>
  /// <param name="secret">Segredo compartilhado do webhook.</param>
  /// <param name="signedContent">Conteúdo textual assinado.</param>
  public static string ComputeHmacSha256Hex(string secret, string signedContent)
  {
    var keyBytes = Encoding.UTF8.GetBytes(secret);
    var payloadBytes = Encoding.UTF8.GetBytes(signedContent);
    var hash = HMACSHA256.HashData(keyBytes, payloadBytes);
    return Convert.ToHexStringLower(hash);
  }

  private Result<SubscriptionWebhookNotification> VerifyAndParseStripe(
    StripeSubscriptionOptions stripe,
    string rawPayload,
    IReadOnlyDictionary<string, string> headers)
  {
    if (!stripe.Enabled || string.IsNullOrWhiteSpace(stripe.WebhookSecret))
    {
      return Result.Failure<SubscriptionWebhookNotification>(SubscriptionErrors.ProviderUnavailable);
    }

    if (!TryGetHeader(headers, "Stripe-Signature", out var signatureHeader))
    {
      return Result.Failure<SubscriptionWebhookNotification>(SubscriptionErrors.InvalidWebhookSignature);
    }

    if (!VerifyStripeSignatureHeader(
          signatureHeader,
          rawPayload,
          stripe.WebhookSecret,
          stripe.WebhookToleranceSeconds,
          timeProvider.GetUtcNow()))
    {
      return Result.Failure<SubscriptionWebhookNotification>(SubscriptionErrors.InvalidWebhookSignature);
    }

    return StripeWebhookPayloadParser.Parse(rawPayload);
  }

  private static Result<SubscriptionWebhookNotification> VerifyAndParseHmacProvider(
    SubscriptionProvider provider,
    bool enabled,
    string webhookSecret,
    string signatureHeaderName,
    string rawPayload,
    IReadOnlyDictionary<string, string> headers)
  {
    if (!enabled || string.IsNullOrWhiteSpace(webhookSecret))
    {
      return Result.Failure<SubscriptionWebhookNotification>(SubscriptionErrors.ProviderUnavailable);
    }

    if (!TryGetHeader(headers, signatureHeaderName, out var receivedSignature))
    {
      return Result.Failure<SubscriptionWebhookNotification>(SubscriptionErrors.InvalidWebhookSignature);
    }

    var expectedSignature = ComputeHmacSha256Hex(webhookSecret, rawPayload);
    if (!FixedTimeEqualsHex(receivedSignature.Trim(), expectedSignature))
    {
      return Result.Failure<SubscriptionWebhookNotification>(SubscriptionErrors.InvalidWebhookSignature);
    }

    try
    {
      using var doc = JsonDocument.Parse(rawPayload);
      var root = doc.RootElement;

      var eventId = root.TryGetProperty("eventId", out var idProp) ? idProp.GetString() : null;
      var eventType = root.TryGetProperty("eventType", out var typeProp) ? typeProp.GetString() : null;

      if (string.IsNullOrWhiteSpace(eventId) || string.IsNullOrWhiteSpace(eventType))
      {
        return Result.Failure<SubscriptionWebhookNotification>(SubscriptionErrors.InvalidWebhookPayload);
      }

      ExternalSubscriptionId? externalSubId = null;
      if (root.TryGetProperty("externalSubscriptionId", out var extProp))
      {
        var extResult = ExternalSubscriptionId.Create(extProp.GetString());
        if (extResult.IsSuccess)
        {
          externalSubId = extResult.Value;
        }
      }

      Guid? userId = root.TryGetProperty("userId", out var userProp) && Guid.TryParse(userProp.GetString(), out var parsedUser)
        ? parsedUser
        : null;

      PlanCode? planCode = null;
      if (root.TryGetProperty("planCode", out var planProp))
      {
        var planResult = PlanCode.Create(planProp.GetString());
        if (planResult.IsSuccess)
        {
          planCode = planResult.Value;
        }
      }

      DateTimeOffset? periodEndUtc = root.TryGetProperty("currentPeriodEndUtc", out var periodProp)
        && DateTimeOffset.TryParse(periodProp.GetString(), out var parsedPeriod)
          ? parsedPeriod.ToUniversalTime()
          : null;

      var kind = eventType.Trim().ToUpperInvariant() switch
      {
        "SUBSCRIPTION_RENEWED" or "SUBSCRIPTION_PURCHASED" or "SUBSCRIPTION_RECOVERED" or "DID_RENEW" or "SUBSCRIBED"
          => SubscriptionWebhookEventKind.ActivatedOrRenewed,
        "SUBSCRIPTION_IN_GRACE_PERIOD" or "DID_FAIL_TO_RENEW"
          => SubscriptionWebhookEventKind.EnteredGracePeriod,
        "SUBSCRIPTION_CANCELED" or "DID_CHANGE_RENEWAL_STATUS"
          => SubscriptionWebhookEventKind.Canceled,
        "SUBSCRIPTION_EXPIRED" or "EXPIRED"
          => SubscriptionWebhookEventKind.Expired,
        "SUBSCRIPTION_REVOKED" or "REFUND" or "REVOKE"
          => SubscriptionWebhookEventKind.Revoked,
        _ => SubscriptionWebhookEventKind.Ignored
      };

      return Result.Success(new SubscriptionWebhookNotification(
        provider,
        eventId,
        eventType,
        kind,
        externalSubId,
        userId,
        planCode,
        periodEndUtc));
    }
    catch (JsonException)
    {
      return Result.Failure<SubscriptionWebhookNotification>(SubscriptionErrors.InvalidWebhookPayload);
    }
  }

  private static bool VerifyStripeSignatureHeader(
    string signatureHeader,
    string rawPayload,
    string secret,
    int toleranceSeconds,
    DateTimeOffset utcNow)
  {
    long? timestamp = null;
    var signatures = new List<string>();

    foreach (var part in signatureHeader.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    {
      var eqIndex = part.IndexOf('=');
      if (eqIndex <= 0)
      {
        continue;
      }

      var key = part[..eqIndex].Trim();
      var val = part[(eqIndex + 1)..].Trim();

      if (key.Equals("t", StringComparison.Ordinal) && long.TryParse(val, out var parsedTs))
      {
        timestamp = parsedTs;
      }
      else if (key.Equals("v1", StringComparison.Ordinal) && !string.IsNullOrEmpty(val))
      {
        signatures.Add(val);
      }
    }

    if (timestamp is null || signatures.Count == 0)
    {
      return false;
    }

    var ageSeconds = Math.Abs(utcNow.ToUnixTimeSeconds() - timestamp.Value);
    if (toleranceSeconds > 0 && ageSeconds > toleranceSeconds)
    {
      return false;
    }

    var signedContent = $"{timestamp.Value}.{rawPayload}";
    var expected = ComputeHmacSha256Hex(secret, signedContent);

    return signatures.Any(sig => FixedTimeEqualsHex(sig, expected));
  }

  private static bool FixedTimeEqualsHex(string candidate, string expectedHex)
  {
    var candidateBytes = Encoding.UTF8.GetBytes(candidate.ToLowerInvariant());
    var expectedBytes = Encoding.UTF8.GetBytes(expectedHex.ToLowerInvariant());

    return candidateBytes.Length == expectedBytes.Length
      && CryptographicOperations.FixedTimeEquals(candidateBytes, expectedBytes);
  }

  private static bool TryGetHeader(
    IReadOnlyDictionary<string, string> headers,
    string name,
    out string value)
  {
    foreach (var (key, val) in headers)
    {
      if (key.Equals(name, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(val))
      {
        value = val;
        return true;
      }
    }

    value = string.Empty;
    return false;
  }
}
