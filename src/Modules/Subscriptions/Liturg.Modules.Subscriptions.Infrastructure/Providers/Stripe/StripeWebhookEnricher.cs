using System.Net.Http.Headers;
using System.Text.Json;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Liturg.Modules.Subscriptions.Infrastructure.Providers.Stripe;

/// <summary>
/// Implementação Stripe da porta <see cref="ISubscriptionWebhookEnricher"/> para resolver a assinatura associada
/// a eventos <c>charge.refunded</c> e <c>charge.dispute.created</c> na API <c>2026-06-24.dahlia</c> (ADR-0050).
/// </summary>
public sealed partial class StripeWebhookEnricher(
  IHttpClientFactory httpClientFactory,
  IOptionsMonitor<SubscriptionsOptions> optionsMonitor,
  ILogger<StripeWebhookEnricher> logger) : ISubscriptionWebhookEnricher
{
  /// <inheritdoc />
  public async Task<Result<ResolvedWebhookChargeContext>> ResolveChargeContextAsync(
    SubscriptionProvider provider,
    string? externalInvoiceId,
    string? externalChargeId,
    CancellationToken cancellationToken = default)
  {
    if (provider != SubscriptionProvider.Stripe)
    {
      return Result.Success(new ResolvedWebhookChargeContext(null, null));
    }

    if (string.IsNullOrWhiteSpace(externalInvoiceId) && string.IsNullOrWhiteSpace(externalChargeId))
    {
      return Result.Success(new ResolvedWebhookChargeContext(null, null));
    }

    var stripe = optionsMonitor.CurrentValue.Stripe;
    var apiKey = stripe.ResolveApiKey();
    if (!stripe.Enabled || string.IsNullOrWhiteSpace(apiKey))
    {
      return Result.Failure<ResolvedWebhookChargeContext>(SubscriptionErrors.ProviderUnavailable);
    }

    try
    {
      var client = httpClientFactory.CreateClient(ConfiguredSubscriptionReceiptVerifier.ProvidersHttpClientName);
      var baseUrl = stripe.ApiBaseUrl.TrimEnd('/');

      // Prioriza consulta direta à fatura quando o invoiceId já está presente no evento.
      if (!string.IsNullOrWhiteSpace(externalInvoiceId))
      {
        var invoiceEndpoint = $"{baseUrl}/v1/invoices/{Uri.EscapeDataString(externalInvoiceId)}";
        var invoiceDocResult = await SendGetJsonAsync(client, invoiceEndpoint, apiKey, stripe.ApiVersion, cancellationToken);
        if (invoiceDocResult.IsFailure)
        {
          return Result.Failure<ResolvedWebhookChargeContext>(invoiceDocResult.Error);
        }

        using var invoiceDoc = invoiceDocResult.Value;
        var root = invoiceDoc.RootElement;
        var subId = TryCreateSubscriptionId(StripeWebhookPayloadParser.ExtractSubscriptionIdFromInvoice(root));
        var custId = StripeWebhookPayloadParser.ExtractCustomerId(root);
        return Result.Success(new ResolvedWebhookChargeContext(subId, custId));
      }

      // Para charge.dispute.created sem invoiceId, consulta a charge expandindo a fatura associada.
      var chargeEndpoint = $"{baseUrl}/v1/charges/{Uri.EscapeDataString(externalChargeId!)}?expand[]=invoice";
      var chargeDocResult = await SendGetJsonAsync(client, chargeEndpoint, apiKey, stripe.ApiVersion, cancellationToken);
      if (chargeDocResult.IsFailure)
      {
        return Result.Failure<ResolvedWebhookChargeContext>(chargeDocResult.Error);
      }

      using var chargeDoc = chargeDocResult.Value;
      var chargeRoot = chargeDoc.RootElement;
      var customerId = StripeWebhookPayloadParser.ExtractCustomerId(chargeRoot);
      ExternalSubscriptionId? subscriptionId = null;

      if (chargeRoot.TryGetProperty("invoice", out var invoiceProp) && invoiceProp.ValueKind == JsonValueKind.Object)
      {
        subscriptionId = TryCreateSubscriptionId(StripeWebhookPayloadParser.ExtractSubscriptionIdFromInvoice(invoiceProp));
        customerId ??= StripeWebhookPayloadParser.ExtractCustomerId(invoiceProp);
      }

      return Result.Success(new ResolvedWebhookChargeContext(subscriptionId, customerId));
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
    {
      LogEnrichmentException(logger, StripeSecretRedactor.Redact(ex.Message));
      return Result.Failure<ResolvedWebhookChargeContext>(SubscriptionErrors.WebhookEnrichmentFailed);
    }
  }

  private async Task<Result<JsonDocument>> SendGetJsonAsync(
    HttpClient client,
    string endpoint,
    string apiKey,
    string apiVersion,
    CancellationToken cancellationToken)
  {
    using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
    if (!string.IsNullOrWhiteSpace(apiVersion))
    {
      request.Headers.TryAddWithoutValidation("Stripe-Version", apiVersion);
    }

    using var response = await client.SendAsync(request, cancellationToken);
    if (!response.IsSuccessStatusCode)
    {
      LogEnrichmentHttpFailure(logger, (int)response.StatusCode);
      return Result.Failure<JsonDocument>(SubscriptionErrors.WebhookEnrichmentFailed);
    }

    var doc = await JsonDocument.ParseAsync(
      await response.Content.ReadAsStreamAsync(cancellationToken),
      cancellationToken: cancellationToken);
    return Result.Success(doc);
  }

  private static ExternalSubscriptionId? TryCreateSubscriptionId(string? raw)
  {
    if (string.IsNullOrWhiteSpace(raw))
    {
      return null;
    }

    var result = ExternalSubscriptionId.Create(raw);
    return result.IsSuccess ? result.Value : null;
  }

  [LoggerMessage(
    Level = LogLevel.Warning,
    Message = "Falha HTTP {StatusCode} ao enriquecer contexto de cobrança/disputa na Stripe.")]
  private static partial void LogEnrichmentHttpFailure(ILogger logger, int statusCode);

  [LoggerMessage(
    Level = LogLevel.Warning,
    Message = "Erro ao enriquecer contexto de cobrança/disputa na Stripe: {ErrorMessage}")]
  private static partial void LogEnrichmentException(ILogger logger, string errorMessage);
}
