using System.Net.Http.Headers;
using System.Text.Json;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;
using Microsoft.Extensions.Options;

namespace Liturg.Modules.Subscriptions.Infrastructure.Providers;

/// <summary>
/// Verificador configurável de recibos de assinatura para Stripe, Google Play e Apple App Store (ADR-0034).
/// </summary>
public sealed class ConfiguredSubscriptionReceiptVerifier(
  IHttpClientFactory httpClientFactory,
  IOptionsMonitor<SubscriptionsOptions> optionsMonitor) : ISubscriptionReceiptVerifier
{
  /// <summary>
  /// Nome do <see cref="HttpClient"/> tipado com timeout curto usado nas verificações externas.
  /// </summary>
  public const string ProvidersHttpClientName = "SubscriptionsProviders";

  /// <inheritdoc />
  public async Task<Result<VerifiedSubscriptionReceipt>> VerifyAsync(
    SubscriptionProvider provider,
    ReceiptToken receiptToken,
    string? productId,
    CancellationToken cancellationToken = default)
  {
    var options = optionsMonitor.CurrentValue;

    return provider switch
    {
      SubscriptionProvider.Stripe => await VerifyStripeAsync(options.Stripe, receiptToken, productId, cancellationToken),
      SubscriptionProvider.GooglePlay => await VerifyGooglePlayAsync(options.GooglePlay, receiptToken, productId, cancellationToken),
      SubscriptionProvider.AppleAppStore => await VerifyAppleAsync(options.AppleAppStore, receiptToken, productId, cancellationToken),
      _ => Result.Failure<VerifiedSubscriptionReceipt>(SubscriptionErrors.InvalidProvider)
    };
  }

  private async Task<Result<VerifiedSubscriptionReceipt>> VerifyStripeAsync(
    StripeSubscriptionOptions stripe,
    ReceiptToken receiptToken,
    string? productId,
    CancellationToken cancellationToken)
  {
    var apiKey = stripe.ResolveApiKey();
    if (!stripe.Enabled || string.IsNullOrWhiteSpace(apiKey))
    {
      return Result.Failure<VerifiedSubscriptionReceipt>(SubscriptionErrors.ProviderUnavailable);
    }

    try
    {
      var client = httpClientFactory.CreateClient(ProvidersHttpClientName);
      var baseUrl = stripe.ApiBaseUrl.TrimEnd('/');
      var isCheckoutSession = receiptToken.Value.StartsWith("cs_", StringComparison.Ordinal);
      var endpoint = isCheckoutSession
        ? $"{baseUrl}/v1/checkout/sessions/{Uri.EscapeDataString(receiptToken.Value)}?expand[]=subscription"
        : $"{baseUrl}/v1/subscriptions/{Uri.EscapeDataString(receiptToken.Value)}";

      using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
      request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
      if (!string.IsNullOrWhiteSpace(stripe.ApiVersion))
      {
        request.Headers.TryAddWithoutValidation("Stripe-Version", stripe.ApiVersion);
      }

      using var response = await client.SendAsync(request, cancellationToken);
      if (!response.IsSuccessStatusCode)
      {
        return Result.Failure<VerifiedSubscriptionReceipt>(SubscriptionErrors.ReceiptVerificationFailed);
      }

      using var doc = await JsonDocument.ParseAsync(
        await response.Content.ReadAsStreamAsync(cancellationToken),
        cancellationToken: cancellationToken);

      var root = doc.RootElement;
      if (isCheckoutSession)
      {
        var mode = root.TryGetProperty("mode", out var modeProp) ? modeProp.GetString() : null;
        if (!string.Equals(mode, "subscription", StringComparison.OrdinalIgnoreCase))
        {
          return Result.Failure<VerifiedSubscriptionReceipt>(SubscriptionErrors.ReceiptVerificationFailed);
        }

        var paymentStatus = root.TryGetProperty("payment_status", out var payStatusProp)
          ? payStatusProp.GetString()
          : null;

        if (!string.Equals(paymentStatus, "paid", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(paymentStatus, "no_payment_required", StringComparison.OrdinalIgnoreCase))
        {
          return Result.Failure<VerifiedSubscriptionReceipt>(SubscriptionErrors.CheckoutPaymentNotCompleted);
        }
      }

      var subElement = isCheckoutSession && root.TryGetProperty("subscription", out var expandedSub)
        && expandedSub.ValueKind == JsonValueKind.Object
          ? expandedSub
          : root;

      var extIdRaw = subElement.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;
      var extIdResult = ExternalSubscriptionId.Create(extIdRaw);
      if (extIdResult.IsFailure)
      {
        return Result.Failure<VerifiedSubscriptionReceipt>(SubscriptionErrors.ReceiptVerificationFailed);
      }

      var statusRaw = subElement.TryGetProperty("status", out var statusProp) ? statusProp.GetString() : null;
      var status = MapStripeStatus(statusRaw);

      var periodEndUnix = ExtractStripeCurrentPeriodEndUnix(subElement);
      if (periodEndUnix <= 0)
      {
        return Result.Failure<VerifiedSubscriptionReceipt>(SubscriptionErrors.ReceiptVerificationFailed);
      }

      var planRaw = ExtractStripePlanCode(subElement)
        ?? (isCheckoutSession ? ExtractMetadataValue(root, "plan_code") : null)
        ?? productId
        ?? "liturg_mensal";
      var planResult = PlanCode.Create(planRaw);
      if (planResult.IsFailure)
      {
        return Result.Failure<VerifiedSubscriptionReceipt>(planResult.Error);
      }

      var customerRaw = ExtractStripeCustomerId(root) ?? ExtractStripeCustomerId(subElement);
      ExternalCustomerId? externalCustomerId = null;
      if (!string.IsNullOrWhiteSpace(customerRaw))
      {
        var customerResult = ExternalCustomerId.Create(customerRaw);
        if (customerResult.IsSuccess)
        {
          externalCustomerId = customerResult.Value;
        }
      }

      var expectedUserId = ExtractStripeExpectedUserId(root, subElement, isCheckoutSession);

      return Result.Success(new VerifiedSubscriptionReceipt(
        SubscriptionProvider.Stripe,
        extIdResult.Value,
        planResult.Value,
        status,
        DateTimeOffset.FromUnixTimeSeconds(periodEndUnix),
        externalCustomerId,
        expectedUserId));
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
    {
      return Result.Failure<VerifiedSubscriptionReceipt>(SubscriptionErrors.ReceiptVerificationFailed);
    }
  }

  private async Task<Result<VerifiedSubscriptionReceipt>> VerifyGooglePlayAsync(
    GooglePlaySubscriptionOptions google,
    ReceiptToken receiptToken,
    string? productId,
    CancellationToken cancellationToken)
  {
    if (!google.Enabled
        || string.IsNullOrWhiteSpace(google.PackageName)
        || string.IsNullOrWhiteSpace(google.AccessToken))
    {
      return Result.Failure<VerifiedSubscriptionReceipt>(SubscriptionErrors.ProviderUnavailable);
    }

    try
    {
      var client = httpClientFactory.CreateClient(ProvidersHttpClientName);
      var url = $"https://androidpublisher.googleapis.com/androidpublisher/v3/applications/{Uri.EscapeDataString(google.PackageName)}/purchases/subscriptionsv2/tokens/{Uri.EscapeDataString(receiptToken.Value)}";

      using var request = new HttpRequestMessage(HttpMethod.Get, url);
      request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", google.AccessToken);

      using var response = await client.SendAsync(request, cancellationToken);
      if (!response.IsSuccessStatusCode)
      {
        return Result.Failure<VerifiedSubscriptionReceipt>(SubscriptionErrors.ReceiptVerificationFailed);
      }

      using var doc = await JsonDocument.ParseAsync(
        await response.Content.ReadAsStreamAsync(cancellationToken),
        cancellationToken: cancellationToken);

      var root = doc.RootElement;
      var orderIdRaw = root.TryGetProperty("latestOrderId", out var orderProp) ? orderProp.GetString() : receiptToken.Value;
      var extIdResult = ExternalSubscriptionId.Create(orderIdRaw);
      if (extIdResult.IsFailure)
      {
        return Result.Failure<VerifiedSubscriptionReceipt>(SubscriptionErrors.ReceiptVerificationFailed);
      }

      var stateRaw = root.TryGetProperty("subscriptionState", out var stateProp) ? stateProp.GetString() : null;
      var status = stateRaw switch
      {
        "SUBSCRIPTION_STATE_ACTIVE" => SubscriptionStatus.Active,
        "SUBSCRIPTION_STATE_IN_GRACE_PERIOD" => SubscriptionStatus.GracePeriod,
        "SUBSCRIPTION_STATE_CANCELED" => SubscriptionStatus.Canceled,
        "SUBSCRIPTION_STATE_EXPIRED" => SubscriptionStatus.Expired,
        "SUBSCRIPTION_STATE_ON_HOLD" or "SUBSCRIPTION_STATE_PAUSED" => SubscriptionStatus.Expired,
        _ => SubscriptionStatus.Expired
      };

      DateTimeOffset periodEnd = default;
      string? planRaw = productId;

      if (root.TryGetProperty("lineItems", out var items)
          && items.ValueKind == JsonValueKind.Array
          && items.GetArrayLength() > 0)
      {
        var first = items[0];
        if (first.TryGetProperty("expiryTime", out var expProp)
            && DateTimeOffset.TryParse(expProp.GetString(), out var parsedExpiry))
        {
          periodEnd = parsedExpiry.ToUniversalTime();
        }

        if (first.TryGetProperty("productId", out var prodProp) && !string.IsNullOrWhiteSpace(prodProp.GetString()))
        {
          planRaw = prodProp.GetString();
        }
      }

      if (periodEnd == default)
      {
        return Result.Failure<VerifiedSubscriptionReceipt>(SubscriptionErrors.ReceiptVerificationFailed);
      }

      var planResult = PlanCode.Create(planRaw ?? "liturg_mensal");
      if (planResult.IsFailure)
      {
        return Result.Failure<VerifiedSubscriptionReceipt>(planResult.Error);
      }

      return Result.Success(new VerifiedSubscriptionReceipt(
        SubscriptionProvider.GooglePlay,
        extIdResult.Value,
        planResult.Value,
        status,
        periodEnd));
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
    {
      return Result.Failure<VerifiedSubscriptionReceipt>(SubscriptionErrors.ReceiptVerificationFailed);
    }
  }

  private async Task<Result<VerifiedSubscriptionReceipt>> VerifyAppleAsync(
    AppleAppStoreSubscriptionOptions apple,
    ReceiptToken receiptToken,
    string? productId,
    CancellationToken cancellationToken)
  {
    if (!apple.Enabled
        || string.IsNullOrWhiteSpace(apple.BundleId)
        || string.IsNullOrWhiteSpace(apple.ApiBearerToken))
    {
      return Result.Failure<VerifiedSubscriptionReceipt>(SubscriptionErrors.ProviderUnavailable);
    }

    try
    {
      var client = httpClientFactory.CreateClient(ProvidersHttpClientName);
      var url = $"https://api.storekit.itunes.apple.com/inApps/v1/subscriptions/{Uri.EscapeDataString(receiptToken.Value)}";

      using var request = new HttpRequestMessage(HttpMethod.Get, url);
      request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apple.ApiBearerToken);

      using var response = await client.SendAsync(request, cancellationToken);
      if (!response.IsSuccessStatusCode)
      {
        return Result.Failure<VerifiedSubscriptionReceipt>(SubscriptionErrors.ReceiptVerificationFailed);
      }

      using var doc = await JsonDocument.ParseAsync(
        await response.Content.ReadAsStreamAsync(cancellationToken),
        cancellationToken: cancellationToken);

      var extIdResult = ExternalSubscriptionId.Create(receiptToken.Value);
      var planResult = PlanCode.Create(productId ?? "liturg_mensal");
      if (extIdResult.IsFailure || planResult.IsFailure)
      {
        return Result.Failure<VerifiedSubscriptionReceipt>(SubscriptionErrors.ReceiptVerificationFailed);
      }

      if (doc.RootElement.TryGetProperty("expiresDate", out var expProp)
          && expProp.TryGetInt64(out var expMs))
      {
        return Result.Success(new VerifiedSubscriptionReceipt(
          SubscriptionProvider.AppleAppStore,
          extIdResult.Value,
          planResult.Value,
          SubscriptionStatus.Active,
          DateTimeOffset.FromUnixTimeMilliseconds(expMs)));
      }

      return Result.Failure<VerifiedSubscriptionReceipt>(SubscriptionErrors.ReceiptVerificationFailed);
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
    {
      return Result.Failure<VerifiedSubscriptionReceipt>(SubscriptionErrors.ReceiptVerificationFailed);
    }
  }

  private static SubscriptionStatus MapStripeStatus(string? status) =>
    status switch
    {
      "active" or "trialing" => SubscriptionStatus.Active,
      "past_due" => SubscriptionStatus.GracePeriod,
      "canceled" => SubscriptionStatus.Canceled,
      "unpaid" or "incomplete_expired" => SubscriptionStatus.Expired,
      _ => SubscriptionStatus.Expired
    };

  private static long ExtractStripeCurrentPeriodEndUnix(JsonElement subElement)
  {
    // Na Stripe API 2026-06-24.dahlia, current_period_end reside em items.data[0].current_period_end.
    if (subElement.TryGetProperty("items", out var items)
        && items.TryGetProperty("data", out var data)
        && data.ValueKind == JsonValueKind.Array
        && data.GetArrayLength() > 0)
    {
      var firstItem = data[0];
      if (firstItem.TryGetProperty("current_period_end", out var itemPeriodProp)
          && itemPeriodProp.TryGetInt64(out var itemUnixSeconds)
          && itemUnixSeconds > 0)
      {
        return itemUnixSeconds;
      }
    }

    if (subElement.TryGetProperty("current_period_end", out var rootPeriodProp)
        && rootPeriodProp.TryGetInt64(out var rootUnixSeconds)
        && rootUnixSeconds > 0)
    {
      return rootUnixSeconds;
    }

    return 0;
  }

  private static string? ExtractStripeCustomerId(JsonElement element)
  {
    if (!element.TryGetProperty("customer", out var customerProp))
    {
      return null;
    }

    return customerProp.ValueKind switch
    {
      JsonValueKind.String => customerProp.GetString(),
      JsonValueKind.Object when customerProp.TryGetProperty("id", out var idProp) => idProp.GetString(),
      _ => null
    };
  }

  private static Guid? ExtractStripeExpectedUserId(
    JsonElement root,
    JsonElement subElement,
    bool isCheckoutSession)
  {
    if (isCheckoutSession
        && root.TryGetProperty("client_reference_id", out var clientRefProp)
        && Guid.TryParse(clientRefProp.GetString(), out var clientRefId)
        && clientRefId != Guid.Empty)
    {
      return clientRefId;
    }

    var raw = (isCheckoutSession ? ExtractMetadataValue(root, "user_id") : null)
      ?? ExtractMetadataValue(subElement, "user_id");

    return Guid.TryParse(raw, out var parsed) && parsed != Guid.Empty ? parsed : null;
  }

  private static string? ExtractMetadataValue(JsonElement element, string key)
  {
    if (element.TryGetProperty("metadata", out var meta)
        && meta.ValueKind == JsonValueKind.Object
        && meta.TryGetProperty(key, out var val)
        && !string.IsNullOrWhiteSpace(val.GetString()))
    {
      return val.GetString();
    }

    return null;
  }

  private static string? ExtractStripePlanCode(JsonElement subElement)
  {
    if (subElement.TryGetProperty("metadata", out var meta)
        && meta.TryGetProperty("plan_code", out var metaPlan)
        && !string.IsNullOrWhiteSpace(metaPlan.GetString()))
    {
      return metaPlan.GetString();
    }

    if (subElement.TryGetProperty("items", out var items)
        && items.TryGetProperty("data", out var data)
        && data.ValueKind == JsonValueKind.Array
        && data.GetArrayLength() > 0)
    {
      var first = data[0];
      if (first.TryGetProperty("price", out var price)
          && price.TryGetProperty("lookup_key", out var lookup)
          && !string.IsNullOrWhiteSpace(lookup.GetString()))
      {
        return lookup.GetString();
      }
    }

    return null;
  }
}
