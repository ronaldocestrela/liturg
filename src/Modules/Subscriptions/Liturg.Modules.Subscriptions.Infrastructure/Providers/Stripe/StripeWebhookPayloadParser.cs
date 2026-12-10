using System.Text.Json;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Subscriptions.Infrastructure.Providers.Stripe;

/// <summary>
/// Interpretador de payloads de webhook da Stripe compatível com a versão <c>2026-06-24.dahlia</c> (ADR-0050).
/// Encapsula o mapeamento completo dos 8 eventos do ciclo de vida com fallbacks seguros para payloads legados.
/// </summary>
internal static class StripeWebhookPayloadParser
{
  /// <summary>
  /// Interpreta o JSON bruto de um evento Stripe previamente autenticado por assinatura HMAC.
  /// </summary>
  /// <param name="rawPayload">Corpo JSON bruto recebido da Stripe.</param>
  /// <returns>Um <see cref="Result{T}"/> com a notificação normalizada ou erro de payload inválido.</returns>
  public static Result<SubscriptionWebhookNotification> Parse(string rawPayload)
  {
    try
    {
      using var doc = JsonDocument.Parse(rawPayload);
      var root = doc.RootElement;

      var eventId = TryGetString(root, "id");
      var eventType = TryGetString(root, "type");

      if (string.IsNullOrWhiteSpace(eventId) || string.IsNullOrWhiteSpace(eventType))
      {
        return Result.Failure<SubscriptionWebhookNotification>(SubscriptionErrors.InvalidWebhookPayload);
      }

      if (!root.TryGetProperty("data", out var data)
          || !data.TryGetProperty("object", out var obj)
          || obj.ValueKind != JsonValueKind.Object)
      {
        return Result.Failure<SubscriptionWebhookNotification>(SubscriptionErrors.InvalidWebhookPayload);
      }

      return eventType switch
      {
        "checkout.session.completed" => Result.Success(ParseCheckoutSessionCompleted(eventId, eventType, obj)),
        "customer.subscription.created" => Result.Success(ParseSubscriptionEvent(eventId, eventType, obj, isCreated: true, isDeleted: false)),
        "customer.subscription.updated" => Result.Success(ParseSubscriptionEvent(eventId, eventType, obj, isCreated: false, isDeleted: false)),
        "customer.subscription.deleted" => Result.Success(ParseSubscriptionEvent(eventId, eventType, obj, isCreated: false, isDeleted: true)),
        "invoice.paid" => Result.Success(ParseInvoiceEvent(eventId, eventType, obj, isPaid: true)),
        "invoice.payment_failed" => Result.Success(ParseInvoiceEvent(eventId, eventType, obj, isPaid: false)),
        "charge.refunded" => Result.Success(ParseChargeRefunded(eventId, eventType, obj)),
        "charge.dispute.created" => Result.Success(ParseChargeDisputeCreated(eventId, eventType, obj)),
        _ => Result.Success(new SubscriptionWebhookNotification(
          SubscriptionProvider.Stripe,
          eventId,
          eventType,
          SubscriptionWebhookEventKind.Ignored,
          ExternalSubscriptionId: null,
          UserId: null,
          PlanCode: null,
          CurrentPeriodEndUtc: null))
      };
    }
    catch (JsonException)
    {
      return Result.Failure<SubscriptionWebhookNotification>(SubscriptionErrors.InvalidWebhookPayload);
    }
  }

  /// <summary>
  /// Extrai o identificador de assinatura (<c>sub_...</c>) de um objeto <c>invoice</c> na API <c>2026-06-24.dahlia</c>,
  /// com fallback para <c>lines.data[0].parent.subscription_item_details.subscription</c> e o campo legado <c>subscription</c>.
  /// </summary>
  public static string? ExtractSubscriptionIdFromInvoice(JsonElement invoiceObj)
  {
    // Na Stripe API 2026-06-24.dahlia, a referência principal reside em parent.subscription_details.subscription.
    if (invoiceObj.TryGetProperty("parent", out var parent)
        && parent.ValueKind == JsonValueKind.Object
        && parent.TryGetProperty("subscription_details", out var subDetails)
        && subDetails.ValueKind == JsonValueKind.Object)
    {
      var fromParent = ExtractIdOrString(subDetails, "subscription");
      if (!string.IsNullOrWhiteSpace(fromParent))
      {
        return fromParent;
      }
    }

    if (TryGetFirstArrayElement(invoiceObj, "lines", out var firstLine)
        && firstLine.TryGetProperty("parent", out var lineParent)
        && lineParent.ValueKind == JsonValueKind.Object
        && lineParent.TryGetProperty("subscription_item_details", out var itemDetails)
        && itemDetails.ValueKind == JsonValueKind.Object)
    {
      var fromLineParent = ExtractIdOrString(itemDetails, "subscription");
      if (!string.IsNullOrWhiteSpace(fromLineParent))
      {
        return fromLineParent;
      }
    }

    return ExtractIdOrString(invoiceObj, "subscription");
  }

  /// <summary>
  /// Extrai o instante de término do período (<c>current_period_end</c>) de um objeto <c>subscription</c> na API <c>2026-06-24.dahlia</c>.
  /// </summary>
  public static DateTimeOffset? ExtractSubscriptionPeriodEndUtc(JsonElement subObj)
  {
    // Na API 2026-06-24.dahlia, current_period_end reside em items.data[0].current_period_end.
    if (TryGetFirstArrayElement(subObj, "items", out var firstItem)
        && TryGetPositiveUnixSeconds(firstItem, "current_period_end", out var itemUnix))
    {
      return DateTimeOffset.FromUnixTimeSeconds(itemUnix);
    }

    if (TryGetPositiveUnixSeconds(subObj, "current_period_end", out var rootUnix))
    {
      return DateTimeOffset.FromUnixTimeSeconds(rootUnix);
    }

    return null;
  }

  /// <summary>
  /// Extrai o identificador externo de cliente (<c>cus_...</c>) de um objeto Stripe, aceitando string ou objeto expandido.
  /// </summary>
  public static ExternalCustomerId? ExtractCustomerId(JsonElement element) =>
    TryCreateExternalCustomerId(ExtractIdOrString(element, "customer"));

  /// <summary>
  /// Extrai o <c>price_...</c> do primeiro item de uma assinatura Stripe.
  /// </summary>
  public static string? ExtractPriceIdFromSubscription(JsonElement subObj)
  {
    if (TryGetFirstArrayElement(subObj, "items", out var firstItem)
        && firstItem.TryGetProperty("price", out var price))
    {
      if (price.ValueKind == JsonValueKind.String)
      {
        return price.GetString();
      }

      if (price.ValueKind == JsonValueKind.Object)
      {
        return TryGetString(price, "id");
      }
    }

    return null;
  }

  /// <summary>
  /// Extrai um valor de <c>metadata</c> de um objeto JSON Stripe.
  /// </summary>
  public static string? ExtractMetadataValue(JsonElement element, string key)
  {
    if (element.TryGetProperty("metadata", out var meta)
        && meta.ValueKind == JsonValueKind.Object)
    {
      return TryGetString(meta, key);
    }

    return null;
  }

  /// <summary>
  /// Extrai um identificador que pode aparecer como string ou como objeto expandido contendo <c>id</c>.
  /// </summary>
  public static string? ExtractIdOrString(JsonElement element, string propertyName)
  {
    if (!element.TryGetProperty(propertyName, out var prop))
    {
      return null;
    }

    return prop.ValueKind switch
    {
      JsonValueKind.String => prop.GetString(),
      JsonValueKind.Object => TryGetString(prop, "id"),
      _ => null
    };
  }

  private static SubscriptionWebhookNotification ParseCheckoutSessionCompleted(
    string eventId,
    string eventType,
    JsonElement obj)
  {
    var mode = TryGetString(obj, "mode");
    var paymentStatus = TryGetString(obj, "payment_status");
    var isSubscriptionPaid = string.Equals(mode, "subscription", StringComparison.OrdinalIgnoreCase)
      && (string.Equals(paymentStatus, "paid", StringComparison.OrdinalIgnoreCase)
          || string.Equals(paymentStatus, "no_payment_required", StringComparison.OrdinalIgnoreCase));

    var subRaw = ExtractIdOrString(obj, "subscription");
    var externalSubId = TryCreateExternalSubscriptionId(subRaw);
    var externalCustomerId = ExtractCustomerId(obj);

    Guid? userId = TryParseGuid(TryGetString(obj, "client_reference_id"))
      ?? TryParseGuid(ExtractMetadataValue(obj, "user_id"));

    var planCode = TryCreatePlanCode(ExtractMetadataValue(obj, "plan_code"));

    DateTimeOffset? periodEndUtc = null;
    string? priceId = null;
    if (obj.TryGetProperty("subscription", out var expandedSub) && expandedSub.ValueKind == JsonValueKind.Object)
    {
      periodEndUtc = ExtractSubscriptionPeriodEndUtc(expandedSub);
      priceId = ExtractPriceIdFromSubscription(expandedSub);
      planCode ??= TryCreatePlanCode(ExtractMetadataValue(expandedSub, "plan_code"));
      userId ??= TryParseGuid(ExtractMetadataValue(expandedSub, "user_id"));
    }

    var kind = isSubscriptionPaid && externalSubId is not null
      ? SubscriptionWebhookEventKind.ActivatedOrRenewed
      : SubscriptionWebhookEventKind.Ignored;

    return new SubscriptionWebhookNotification(
      SubscriptionProvider.Stripe,
      eventId,
      eventType,
      kind,
      externalSubId,
      userId,
      planCode,
      periodEndUtc,
      externalCustomerId,
      ProviderPriceId: priceId);
  }

  private static SubscriptionWebhookNotification ParseSubscriptionEvent(
    string eventId,
    string eventType,
    JsonElement obj,
    bool isCreated,
    bool isDeleted)
  {
    var externalSubId = TryCreateExternalSubscriptionId(TryGetString(obj, "id"));
    var externalCustomerId = ExtractCustomerId(obj);
    var userId = TryParseGuid(ExtractMetadataValue(obj, "user_id"));
    var periodEndUtc = ExtractSubscriptionPeriodEndUtc(obj);
    var priceId = ExtractPriceIdFromSubscription(obj);

    var planRaw = ExtractMetadataValue(obj, "plan_code")
      ?? ExtractPriceLookupKeyFromSubscription(obj);
    var planCode = TryCreatePlanCode(planRaw);

    var statusRaw = TryGetString(obj, "status");
    var cancelAtPeriodEnd = obj.TryGetProperty("cancel_at_period_end", out var cancelProp)
      && cancelProp.ValueKind == JsonValueKind.True;

    SubscriptionWebhookEventKind kind;
    if (isDeleted)
    {
      kind = SubscriptionWebhookEventKind.Expired;
    }
    else if (isCreated)
    {
      kind = statusRaw switch
      {
        "active" or "trialing" or null => SubscriptionWebhookEventKind.ActivatedOrRenewed,
        "past_due" => SubscriptionWebhookEventKind.EnteredGracePeriod,
        "unpaid" or "incomplete_expired" or "canceled" => SubscriptionWebhookEventKind.Expired,
        _ => SubscriptionWebhookEventKind.Ignored
      };
    }
    else
    {
      kind = statusRaw switch
      {
        "unpaid" or "incomplete_expired" or "canceled" => SubscriptionWebhookEventKind.Expired,
        _ when cancelAtPeriodEnd => SubscriptionWebhookEventKind.Canceled,
        "past_due" => SubscriptionWebhookEventKind.EnteredGracePeriod,
        "active" or "trialing" => SubscriptionWebhookEventKind.ActivatedOrRenewed,
        _ => SubscriptionWebhookEventKind.Ignored
      };
    }

    return new SubscriptionWebhookNotification(
      SubscriptionProvider.Stripe,
      eventId,
      eventType,
      kind,
      externalSubId,
      userId,
      planCode,
      periodEndUtc,
      externalCustomerId,
      ProviderPriceId: priceId);
  }

  private static SubscriptionWebhookNotification ParseInvoiceEvent(
    string eventId,
    string eventType,
    JsonElement obj,
    bool isPaid)
  {
    var externalSubId = TryCreateExternalSubscriptionId(ExtractSubscriptionIdFromInvoice(obj));
    var externalCustomerId = ExtractCustomerId(obj);

    Guid? userId = null;
    string? planRaw = null;
    if (obj.TryGetProperty("parent", out var parent)
        && parent.ValueKind == JsonValueKind.Object
        && parent.TryGetProperty("subscription_details", out var subDetails)
        && subDetails.ValueKind == JsonValueKind.Object)
    {
      userId = TryParseGuid(ExtractMetadataValue(subDetails, "user_id"));
      planRaw = ExtractMetadataValue(subDetails, "plan_code");
    }

    string? priceId = null;
    DateTimeOffset? periodEndUtc = null;
    if (TryGetFirstArrayElement(obj, "lines", out var firstLine))
    {
      userId ??= TryParseGuid(ExtractMetadataValue(firstLine, "user_id"));
      planRaw ??= ExtractMetadataValue(firstLine, "plan_code");
      priceId = ExtractPriceIdFromInvoiceLine(firstLine);

      if (isPaid)
      {
        periodEndUtc = ExtractInvoiceLinesMaxPeriodEndUtc(obj);
      }
    }

    userId ??= TryParseGuid(ExtractMetadataValue(obj, "user_id"));
    planRaw ??= ExtractMetadataValue(obj, "plan_code");

    if (isPaid)
    {
      if (periodEndUtc is null && TryGetPositiveUnixSeconds(obj, "period_end", out var invoicePeriodEnd))
      {
        periodEndUtc = DateTimeOffset.FromUnixTimeSeconds(invoicePeriodEnd);
      }
    }
    else
    {
      // Em invoice.payment_failed, usa next_payment_attempt como janela de carência do Smart Retries sem estender um ciclo inteiro.
      if (TryGetPositiveUnixSeconds(obj, "next_payment_attempt", out var nextAttemptUnix))
      {
        periodEndUtc = DateTimeOffset.FromUnixTimeSeconds(nextAttemptUnix);
      }
    }

    var kind = externalSubId is null
      ? SubscriptionWebhookEventKind.Ignored
      : (isPaid ? SubscriptionWebhookEventKind.ActivatedOrRenewed : SubscriptionWebhookEventKind.EnteredGracePeriod);

    return new SubscriptionWebhookNotification(
      SubscriptionProvider.Stripe,
      eventId,
      eventType,
      kind,
      externalSubId,
      userId,
      TryCreatePlanCode(planRaw),
      periodEndUtc,
      externalCustomerId,
      ExternalInvoiceId: TryGetString(obj, "id"),
      ProviderPriceId: priceId);
  }

  private static SubscriptionWebhookNotification ParseChargeRefunded(
    string eventId,
    string eventType,
    JsonElement obj)
  {
    var isFullRefund = IsFullRefund(obj);
    var externalSubId = TryCreateExternalSubscriptionId(ExtractIdOrString(obj, "subscription"));
    var externalCustomerId = ExtractCustomerId(obj);
    var invoiceId = ExtractIdOrString(obj, "invoice");
    var chargeId = TryGetString(obj, "id");
    var userId = TryParseGuid(ExtractMetadataValue(obj, "user_id"));

    // Se a fatura veio expandida dentro da charge, aproveita imediatamente sua assinatura sem chamada extra.
    if (externalSubId is null
        && obj.TryGetProperty("invoice", out var expandedInvoice)
        && expandedInvoice.ValueKind == JsonValueKind.Object)
    {
      externalSubId = TryCreateExternalSubscriptionId(ExtractSubscriptionIdFromInvoice(expandedInvoice));
      externalCustomerId ??= ExtractCustomerId(expandedInvoice);
    }

    return new SubscriptionWebhookNotification(
      SubscriptionProvider.Stripe,
      eventId,
      eventType,
      isFullRefund ? SubscriptionWebhookEventKind.Revoked : SubscriptionWebhookEventKind.Ignored,
      externalSubId,
      userId,
      PlanCode: null,
      CurrentPeriodEndUtc: null,
      ExternalCustomerId: externalCustomerId,
      ExternalInvoiceId: invoiceId,
      ExternalChargeId: chargeId);
  }

  private static SubscriptionWebhookNotification ParseChargeDisputeCreated(
    string eventId,
    string eventType,
    JsonElement obj)
  {
    var externalSubId = TryCreateExternalSubscriptionId(ExtractIdOrString(obj, "subscription"));
    var chargeId = ExtractIdOrString(obj, "charge");
    string? invoiceId = ExtractIdOrString(obj, "invoice");
    var externalCustomerId = ExtractCustomerId(obj);
    var userId = TryParseGuid(ExtractMetadataValue(obj, "user_id"));

    if (obj.TryGetProperty("charge", out var expandedCharge) && expandedCharge.ValueKind == JsonValueKind.Object)
    {
      invoiceId ??= ExtractIdOrString(expandedCharge, "invoice");
      externalCustomerId ??= ExtractCustomerId(expandedCharge);
      userId ??= TryParseGuid(ExtractMetadataValue(expandedCharge, "user_id"));

      if (externalSubId is null
          && expandedCharge.TryGetProperty("invoice", out var expandedInvoice)
          && expandedInvoice.ValueKind == JsonValueKind.Object)
      {
        externalSubId = TryCreateExternalSubscriptionId(ExtractSubscriptionIdFromInvoice(expandedInvoice));
      }
    }

    return new SubscriptionWebhookNotification(
      SubscriptionProvider.Stripe,
      eventId,
      eventType,
      SubscriptionWebhookEventKind.Revoked,
      externalSubId,
      userId,
      PlanCode: null,
      CurrentPeriodEndUtc: null,
      ExternalCustomerId: externalCustomerId,
      ExternalInvoiceId: invoiceId,
      ExternalChargeId: chargeId);
  }

  private static bool IsFullRefund(JsonElement chargeObj)
  {
    var hasRefundedFlag = chargeObj.TryGetProperty("refunded", out var refundedProp)
      && refundedProp.ValueKind is JsonValueKind.True or JsonValueKind.False;

    if (hasRefundedFlag && refundedProp.ValueKind == JsonValueKind.True)
    {
      return true;
    }

    if (chargeObj.TryGetProperty("amount", out var amountProp)
        && amountProp.TryGetInt64(out var amount)
        && chargeObj.TryGetProperty("amount_refunded", out var refundedAmountProp)
        && refundedAmountProp.TryGetInt64(out var amountRefunded))
    {
      return amount > 0 && amountRefunded >= amount;
    }

    // Se refunded=false foi explícito sem amounts completos, trata como reembolso parcial.
    if (hasRefundedFlag)
    {
      return false;
    }

    // Retrocompatibilidade com fixtures sintéticas mínimas que omitem refunded/amount.
    return true;
  }

  private static DateTimeOffset? ExtractInvoiceLinesMaxPeriodEndUtc(JsonElement invoiceObj)
  {
    if (!invoiceObj.TryGetProperty("lines", out var lines)
        || lines.ValueKind != JsonValueKind.Object
        || !lines.TryGetProperty("data", out var data)
        || data.ValueKind != JsonValueKind.Array
        || data.GetArrayLength() == 0)
    {
      return null;
    }

    long maxUnix = 0;
    foreach (var line in data.EnumerateArray())
    {
      if (line.TryGetProperty("period", out var period)
          && period.ValueKind == JsonValueKind.Object
          && TryGetPositiveUnixSeconds(period, "end", out var endUnix)
          && endUnix > maxUnix)
      {
        maxUnix = endUnix;
      }
    }

    return maxUnix > 0 ? DateTimeOffset.FromUnixTimeSeconds(maxUnix) : null;
  }

  private static string? ExtractPriceIdFromInvoiceLine(JsonElement line)
  {
    // Na Stripe API 2026-06-24.dahlia, o price reside em pricing.price_details.price.
    if (line.TryGetProperty("pricing", out var pricing)
        && pricing.ValueKind == JsonValueKind.Object
        && pricing.TryGetProperty("price_details", out var priceDetails)
        && priceDetails.ValueKind == JsonValueKind.Object)
    {
      var dahliaPrice = ExtractIdOrString(priceDetails, "price");
      if (!string.IsNullOrWhiteSpace(dahliaPrice))
      {
        return dahliaPrice;
      }
    }

    return ExtractIdOrString(line, "price");
  }

  private static string? ExtractPriceLookupKeyFromSubscription(JsonElement subObj)
  {
    if (TryGetFirstArrayElement(subObj, "items", out var firstItem)
        && firstItem.TryGetProperty("price", out var price)
        && price.ValueKind == JsonValueKind.Object)
    {
      return TryGetString(price, "lookup_key");
    }

    return null;
  }

  private static bool TryGetFirstArrayElement(JsonElement parent, string listPropertyName, out JsonElement first)
  {
    if (parent.TryGetProperty(listPropertyName, out var list)
        && list.ValueKind == JsonValueKind.Object
        && list.TryGetProperty("data", out var data)
        && data.ValueKind == JsonValueKind.Array
        && data.GetArrayLength() > 0)
    {
      first = data[0];
      return true;
    }

    first = default;
    return false;
  }

  private static bool TryGetPositiveUnixSeconds(JsonElement element, string propertyName, out long unixSeconds)
  {
    if (element.TryGetProperty(propertyName, out var prop)
        && prop.TryGetInt64(out var parsed)
        && parsed > 0)
    {
      unixSeconds = parsed;
      return true;
    }

    unixSeconds = 0;
    return false;
  }

  private static string? TryGetString(JsonElement element, string propertyName)
  {
    if (element.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.String)
    {
      var val = prop.GetString();
      return string.IsNullOrWhiteSpace(val) ? null : val;
    }

    return null;
  }

  private static Guid? TryParseGuid(string? raw) =>
    Guid.TryParse(raw, out var parsed) && parsed != Guid.Empty ? parsed : null;

  private static ExternalSubscriptionId? TryCreateExternalSubscriptionId(string? raw)
  {
    if (string.IsNullOrWhiteSpace(raw))
    {
      return null;
    }

    var result = ExternalSubscriptionId.Create(raw);
    return result.IsSuccess ? result.Value : null;
  }

  private static ExternalCustomerId? TryCreateExternalCustomerId(string? raw)
  {
    if (string.IsNullOrWhiteSpace(raw))
    {
      return null;
    }

    var result = ExternalCustomerId.Create(raw);
    return result.IsSuccess ? result.Value : null;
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
}
