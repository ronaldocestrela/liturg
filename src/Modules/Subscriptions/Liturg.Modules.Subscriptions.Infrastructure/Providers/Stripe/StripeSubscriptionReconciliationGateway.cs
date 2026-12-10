using System.Net.Http.Headers;
using System.Text.Json;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Liturg.Modules.Subscriptions.Infrastructure.Providers.Stripe;

/// <summary>
/// Implementação Stripe da porta <see cref="ISubscriptionReconciliationGateway"/> para consulta autoritativa
/// de assinaturas na API <c>2026-06-24.dahlia</c> (ADR-0049 / ADR-0050).
/// </summary>
public sealed partial class StripeSubscriptionReconciliationGateway(
  IHttpClientFactory httpClientFactory,
  IOptionsMonitor<SubscriptionsOptions> optionsMonitor,
  IPaymentPlanCatalog planCatalog,
  ILogger<StripeSubscriptionReconciliationGateway> logger) : ISubscriptionReconciliationGateway
{
  /// <inheritdoc />
  public async Task<Result<ReconciledSubscriptionSnapshot>> FetchSubscriptionAsync(
    SubscriptionProvider provider,
    ExternalSubscriptionId externalSubscriptionId,
    CancellationToken cancellationToken = default)
  {
    if (provider != SubscriptionProvider.Stripe)
    {
      return Result.Failure<ReconciledSubscriptionSnapshot>(SubscriptionErrors.InvalidProvider);
    }

    var stripe = optionsMonitor.CurrentValue.Stripe;
    var apiKey = stripe.ResolveApiKey();
    if (!stripe.Enabled || string.IsNullOrWhiteSpace(apiKey))
    {
      return Result.Failure<ReconciledSubscriptionSnapshot>(SubscriptionErrors.ProviderUnavailable);
    }

    try
    {
      var client = httpClientFactory.CreateClient(ConfiguredSubscriptionReceiptVerifier.ProvidersHttpClientName);
      var baseUrl = stripe.ApiBaseUrl.TrimEnd('/');
      var endpoint = $"{baseUrl}/v1/subscriptions/{Uri.EscapeDataString(externalSubscriptionId.Value)}";

      using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
      request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
      if (!string.IsNullOrWhiteSpace(stripe.ApiVersion))
      {
        request.Headers.TryAddWithoutValidation("Stripe-Version", stripe.ApiVersion);
      }

      using var response = await client.SendAsync(request, cancellationToken);
      if (!response.IsSuccessStatusCode)
      {
        LogReconciliationHttpFailure(logger, externalSubscriptionId.Value, (int)response.StatusCode);
        return Result.Failure<ReconciledSubscriptionSnapshot>(SubscriptionErrors.WebhookEnrichmentFailed);
      }

      using var doc = await JsonDocument.ParseAsync(
        await response.Content.ReadAsStreamAsync(cancellationToken),
        cancellationToken: cancellationToken);

      var root = doc.RootElement;
      var periodEndUtc = StripeWebhookPayloadParser.ExtractSubscriptionPeriodEndUtc(root);
      if (periodEndUtc is null)
      {
        return Result.Failure<ReconciledSubscriptionSnapshot>(SubscriptionErrors.WebhookEnrichmentFailed);
      }

      var externalCustomerId = StripeWebhookPayloadParser.ExtractCustomerId(root);
      var priceId = StripeWebhookPayloadParser.ExtractPriceIdFromSubscription(root);
      var planCode = (!string.IsNullOrWhiteSpace(priceId)
          ? planCatalog.ResolvePlanCodeByPriceId(SubscriptionProvider.Stripe, priceId)
          : null)
        ?? TryCreatePlanCode(StripeWebhookPayloadParser.ExtractMetadataValue(root, "plan_code"))
        ?? PlanCode.Create("liturg_mensal").Value;

      var status = MapStatus(root);
      var userIdRaw = StripeWebhookPayloadParser.ExtractMetadataValue(root, "user_id");
      Guid? userId = Guid.TryParse(userIdRaw, out var parsedUser) && parsedUser != Guid.Empty ? parsedUser : null;

      return Result.Success(new ReconciledSubscriptionSnapshot(
        SubscriptionProvider.Stripe,
        externalSubscriptionId,
        externalCustomerId,
        planCode,
        status,
        periodEndUtc.Value,
        userId));
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
    {
      LogReconciliationException(logger, externalSubscriptionId.Value, StripeSecretRedactor.Redact(ex.Message));
      return Result.Failure<ReconciledSubscriptionSnapshot>(SubscriptionErrors.WebhookEnrichmentFailed);
    }
  }

  private static SubscriptionStatus MapStatus(JsonElement subElement)
  {
    var statusRaw = subElement.TryGetProperty("status", out var statusProp) ? statusProp.GetString() : null;
    var cancelAtPeriodEnd = subElement.TryGetProperty("cancel_at_period_end", out var cancelProp)
      && cancelProp.ValueKind == JsonValueKind.True;

    return statusRaw switch
    {
      "unpaid" or "incomplete_expired" or "canceled" => SubscriptionStatus.Expired,
      _ when cancelAtPeriodEnd => SubscriptionStatus.Canceled,
      "past_due" => SubscriptionStatus.GracePeriod,
      "active" or "trialing" => SubscriptionStatus.Active,
      _ => SubscriptionStatus.Expired
    };
  }

  private static PlanCode? TryCreatePlanCode(string? raw)
  {
    if (string.IsNullOrWhiteSpace(raw))
    {
      return null;
    }

    var result = PlanCode.Create(raw);
    return result.IsSuccess ? result.Value : null;
  }

  [LoggerMessage(
    Level = LogLevel.Warning,
    Message = "Falha HTTP {StatusCode} ao consultar assinatura {ExternalSubscriptionId} na Stripe para reconciliação.")]
  private static partial void LogReconciliationHttpFailure(
    ILogger logger,
    string externalSubscriptionId,
    int statusCode);

  [LoggerMessage(
    Level = LogLevel.Warning,
    Message = "Erro ao consultar assinatura {ExternalSubscriptionId} na Stripe: {ErrorMessage}")]
  private static partial void LogReconciliationException(
    ILogger logger,
    string externalSubscriptionId,
    string errorMessage);
}
