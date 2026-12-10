using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Liturg.Modules.Subscriptions.Api;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.Modules.Subscriptions.Infrastructure.Providers;
using Liturg.SharedKernel;
using Liturg.Tests.Integration.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Tests.Integration.Subscriptions;

/// <summary>
/// Testa o fluxo ponta a ponta dos endpoints de assinaturas, bloqueio 403/liberação 200 e webhooks assinados.
/// </summary>
[Collection(nameof(SqlIntegrationCollection))]
public sealed class SubscriptionsEndpointTests : IDisposable
{
  private readonly LiturgWebApplicationFactory _factory;
  private readonly HttpClient _client;

  /// <summary>
  /// Inicializa o teste com o host configurado contra o SQL Server de integração.
  /// </summary>
  public SubscriptionsEndpointTests(SqlServerFixture sql)
  {
    _factory = new LiturgWebApplicationFactory(sql);
    _client = _factory.CreateClient();
  }

  /// <inheritdoc />
  public void Dispose() => _factory.Dispose();

  [Fact]
  public async Task Unauthenticated_requests_to_protected_subscription_routes_return_401()
  {
    var currentResponse = await _client.GetAsync("/assinaturas/atual");
    var accessResponse = await _client.GetAsync("/assinaturas/acesso");
    var checkoutResponse = await _client.PostAsJsonAsync(
      "/assinaturas/checkout",
      new CreateCheckoutSessionRequest("liturg_mensal", "/assistente"));
    var portalResponse = await _client.PostAsJsonAsync(
      "/assinaturas/portal",
      new CreatePortalSessionRequest("/conta"));

    Assert.Equal(HttpStatusCode.Unauthorized, currentResponse.StatusCode);
    Assert.Equal(HttpStatusCode.Unauthorized, accessResponse.StatusCode);
    Assert.Equal(HttpStatusCode.Unauthorized, checkoutResponse.StatusCode);
    Assert.Equal(HttpStatusCode.Unauthorized, portalResponse.StatusCode);
  }

  [Fact]
  public async Task Dynamic_checkout_and_receipt_verification_flow_enforces_ownership_and_blocks_duplicate_checkout()
  {
    // 1. Catálogo público lista planos sem vazar identificadores internos price_...
    var plansResponse = await _client.GetAsync("/assinaturas/planos");
    Assert.Equal(HttpStatusCode.OK, plansResponse.StatusCode);
    var plansRaw = await plansResponse.Content.ReadAsStringAsync();
    Assert.DoesNotContain("price_int_", plansRaw, StringComparison.Ordinal);

    var plans = JsonSerializer.Deserialize<SubscriptionPlansResponse>(
      plansRaw,
      new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
    Assert.NotNull(plans);
    Assert.True(plans!.IsWebCheckoutEnabled);
    Assert.Equal("stripe", plans.Provider);
    Assert.Equal(2, plans.Plans.Count);

    var (userId, token) = await RegisterAndGetUserAsync();
    _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    // 2. Open Redirect em returnPath é bloqueado com 400 Bad Request.
    var badRedirect = await _client.PostAsJsonAsync(
      "/assinaturas/checkout",
      new CreateCheckoutSessionRequest("liturg_mensal", "https://evil.example"));
    Assert.Equal(HttpStatusCode.BadRequest, badRedirect.StatusCode);

    // 3. POST /assinaturas/checkout cria sessão, vincula BillingCustomer no SQL e retorna 200 OK.
    var checkoutResponse = await _client.PostAsJsonAsync(
      "/assinaturas/checkout",
      new CreateCheckoutSessionRequest("liturg_anual", "/assistente"));
    Assert.Equal(HttpStatusCode.OK, checkoutResponse.StatusCode);
    var checkout = await checkoutResponse.Content.ReadFromJsonAsync<CreateCheckoutSessionResponse>();
    Assert.NotNull(checkout);
    Assert.StartsWith("https://checkout.stripe.com/c/pay/cs_int_", checkout!.CheckoutUrl, StringComparison.Ordinal);
    Assert.Equal("stripe", checkout.Provider);
    Assert.NotNull(_factory.CheckoutState.LastRequest);
    Assert.Equal("price_int_anual", _factory.CheckoutState.LastRequest!.ProviderPriceId);
    Assert.NotNull(_factory.CheckoutState.LastRequest.CustomerEmail);

    var expectedCustomerId = ExternalCustomerId.Create($"cus_int_{userId:N}").Value;
    var externalSubId = ExternalSubscriptionId.Create($"sub_int_checkout_{Guid.NewGuid():N}").Value;

    // 4. Sessão pertencente a outro usuário é rejeitada com 403 Forbidden.
    _factory.ReceiptState.Next = Result.Success(new VerifiedSubscriptionReceipt(
      SubscriptionProvider.Stripe,
      externalSubId,
      PlanCode.Create("liturg_anual").Value,
      SubscriptionStatus.Active,
      DateTimeOffset.UtcNow.AddDays(365),
      expectedCustomerId,
      ExpectedUserId: Guid.NewGuid()));

    var forbiddenVerify = await _client.PostAsJsonAsync(
      "/assinaturas/recibos/verificar",
      new VerifyReceiptRequest("stripe", checkout.SessionId));
    Assert.Equal(HttpStatusCode.Forbidden, forbiddenVerify.StatusCode);

    // 5. Sessão pertencente ao titular ativa o entitlement e libera GET /assinaturas/acesso.
    _factory.ReceiptState.Next = Result.Success(new VerifiedSubscriptionReceipt(
      SubscriptionProvider.Stripe,
      externalSubId,
      PlanCode.Create("liturg_anual").Value,
      SubscriptionStatus.Active,
      DateTimeOffset.UtcNow.AddDays(365),
      expectedCustomerId,
      ExpectedUserId: userId));

    var verifyResponse = await _client.PostAsJsonAsync(
      "/assinaturas/recibos/verificar",
      new VerifyReceiptRequest("stripe", checkout.SessionId));
    Assert.Equal(HttpStatusCode.OK, verifyResponse.StatusCode);

    var accessResponse = await _client.GetAsync("/assinaturas/acesso");
    Assert.Equal(HttpStatusCode.OK, accessResponse.StatusCode);

    // 6. Novo checkout para usuário já assinante retorna 409 Conflict com ProblemDetails.
    var duplicateCheckout = await _client.PostAsJsonAsync(
      "/assinaturas/checkout",
      new CreateCheckoutSessionRequest("liturg_mensal", "/conta"));
    Assert.Equal(HttpStatusCode.Conflict, duplicateCheckout.StatusCode);
    Assert.Equal("application/problem+json", duplicateCheckout.Content.Headers.ContentType?.MediaType);
    using var conflictDoc = JsonDocument.Parse(await duplicateCheckout.Content.ReadAsStringAsync());
    Assert.Equal("subscriptions.active_subscription_exists", conflictDoc.RootElement.GetProperty("code").GetString());
  }

  [Fact]
  public async Task Full_entitlement_lifecycle_blocks_403_unlocks_200_and_revokes_immediately_via_webhook()
  {
    var token = await RegisterAndGetAccessTokenAsync();
    _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    // 1. Usuário autenticado sem assinatura -> 403 Forbidden com ProblemDetails padronizado.
    var deniedResponse = await _client.GetAsync("/assinaturas/acesso");
    Assert.Equal(HttpStatusCode.Forbidden, deniedResponse.StatusCode);
    Assert.Equal("application/problem+json", deniedResponse.Content.Headers.ContentType?.MediaType);

    using (var problemDoc = JsonDocument.Parse(await deniedResponse.Content.ReadAsStringAsync()))
    {
      Assert.Equal("subscriptions.inactive", problemDoc.RootElement.GetProperty("code").GetString());
      Assert.Equal("Forbidden", problemDoc.RootElement.GetProperty("errorType").GetString());
    }

    // 2. Validação síncrona de recibo pós-compra libera o acesso imediatamente.
    var externalSubId = $"sub_int_{Guid.NewGuid():N}";
    _factory.ReceiptState.Next = Result.Success(new VerifiedSubscriptionReceipt(
      SubscriptionProvider.Stripe,
      ExternalSubscriptionId.Create(externalSubId).Value,
      PlanCode.Create("liturg_mensal").Value,
      SubscriptionStatus.Active,
      DateTimeOffset.UtcNow.AddDays(30)));

    var verifyResponse = await _client.PostAsJsonAsync(
      "/assinaturas/recibos/verificar",
      new VerifyReceiptRequest("stripe", "cs_test_checkout_123", "liturg_mensal"));

    Assert.Equal(HttpStatusCode.OK, verifyResponse.StatusCode);
    var synced = await verifyResponse.Content.ReadFromJsonAsync<CurrentSubscriptionResponse>();
    Assert.NotNull(synced);
    Assert.True(synced!.HasActiveAccess);
    Assert.Equal("liturg_mensal", synced.PlanCode);

    // 3. Rota protegida por RequireActiveSubscription agora libera 200 OK com o mesmo JWT.
    var allowedResponse = await _client.GetAsync("/assinaturas/acesso");
    Assert.Equal(HttpStatusCode.OK, allowedResponse.StatusCode);
    var access = await allowedResponse.Content.ReadFromJsonAsync<SubscriptionAccessResponse>();
    Assert.NotNull(access);
    Assert.True(access!.HasActiveAccess);
    Assert.Equal("liturg_mensal", access.PlanCode);

    // 4. Webhook assinado de estorno (charge.refunded) revoga imediatamente sem esperar expiração do JWT.
    var eventId = $"evt_int_{Guid.NewGuid():N}";
    var webhookPayload = $$"""
      {
        "id": "{{eventId}}",
        "type": "charge.refunded",
        "data": {
          "object": {
            "id": "ch_123",
            "subscription": "{{externalSubId}}"
          }
        }
      }
      """;

    var firstWebhook = await SendSignedStripeWebhookAsync(webhookPayload);
    Assert.Equal(HttpStatusCode.OK, firstWebhook.StatusCode);
    var ack1 = await firstWebhook.Content.ReadFromJsonAsync<WebhookAckResponse>();
    Assert.NotNull(ack1);
    Assert.Equal("Processed", ack1!.Status);

    // 5. Mesma conta com o mesmo JWT volta a receber 403 Forbidden imediatamente.
    var revokedAccessResponse = await _client.GetAsync("/assinaturas/acesso");
    Assert.Equal(HttpStatusCode.Forbidden, revokedAccessResponse.StatusCode);

    // 6. Reenvio do mesmo evento de webhook retorna 200 OK com status Duplicate.
    var duplicateWebhook = await SendSignedStripeWebhookAsync(webhookPayload);
    Assert.Equal(HttpStatusCode.OK, duplicateWebhook.StatusCode);
    var ack2 = await duplicateWebhook.Content.ReadFromJsonAsync<WebhookAckResponse>();
    Assert.NotNull(ack2);
    Assert.Equal("Duplicate", ack2!.Status);
  }

  [Fact]
  public async Task Webhook_with_invalid_signature_returns_401_problem_details()
  {
    using var request = new HttpRequestMessage(HttpMethod.Post, "/assinaturas/webhooks/stripe")
    {
      Content = new StringContent("""{"id":"evt_bad","type":"charge.refunded","data":{"object":{"id":"sub_x"}}}""", Encoding.UTF8, "application/json")
    };
    request.Headers.Add("Stripe-Signature", $"t={DateTimeOffset.UtcNow.ToUnixTimeSeconds()},v1=invalid_sig");

    var response = await _client.SendAsync(request);
    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }

  [Fact]
  public async Task Stripe_dahlia_webhooks_cover_checkout_completed_out_of_order_grace_recovery_cancel_expire_and_dispute()
  {
    // Cenário A: checkout.session.completed ativa assinatura sem precisar de /recibos/verificar,
    // seguido por GracePeriod -> Active (recuperação), Canceled -> Expired e revogação via dispute.
    var (userId, token) = await RegisterAndGetUserAsync();
    _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    var subId = $"sub_dahlia_int_{Guid.NewGuid():N}";
    var custId = $"cus_dahlia_int_{Guid.NewGuid():N}";
    var initialPeriodEnd = DateTimeOffset.UtcNow.AddDays(30);

    _factory.ReconciliationState.Next = Result.Success(new ReconciledSubscriptionSnapshot(
      SubscriptionProvider.Stripe,
      ExternalSubscriptionId.Create(subId).Value,
      ExternalCustomerId.Create(custId).Value,
      PlanCode.Create("liturg_mensal").Value,
      SubscriptionStatus.Active,
      initialPeriodEnd,
      userId));

    var checkoutEvent = $$"""
      {
        "id": "evt_cs_int_{{Guid.NewGuid():N}}",
        "type": "checkout.session.completed",
        "data": {
          "object": {
            "id": "cs_int_dahlia_01",
            "mode": "subscription",
            "payment_status": "paid",
            "customer": "{{custId}}",
            "subscription": "{{subId}}",
            "client_reference_id": "{{userId}}",
            "metadata": { "plan_code": "liturg_mensal" }
          }
        }
      }
      """;

    var csResp = await SendSignedStripeWebhookAsync(checkoutEvent);
    Assert.Equal(HttpStatusCode.OK, csResp.StatusCode);
    Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/assinaturas/acesso")).StatusCode);

    // Transição Active -> GracePeriod (invoice.payment_failed com next_payment_attempt mantém acesso).
    var paymentFailedEvent = $$"""
      {
        "id": "evt_fail_int_{{Guid.NewGuid():N}}",
        "type": "invoice.payment_failed",
        "data": {
          "object": {
            "id": "in_fail_int_01",
            "customer": "{{custId}}",
            "next_payment_attempt": {{DateTimeOffset.UtcNow.AddDays(3).ToUnixTimeSeconds()}},
            "parent": { "subscription_details": { "subscription": "{{subId}}" } }
          }
        }
      }
      """;

    Assert.Equal(HttpStatusCode.OK, (await SendSignedStripeWebhookAsync(paymentFailedEvent)).StatusCode);
    var graceSub = await _client.GetFromJsonAsync<CurrentSubscriptionResponse>("/assinaturas/atual");
    Assert.Equal("GracePeriod", graceSub!.Status);
    Assert.True(graceSub.HasActiveAccess);

    // Recuperação GracePeriod -> Active (invoice.paid com formato dahlia + upgrade de plano via price_int_anual).
    var renewedPeriodEnd = DateTimeOffset.UtcNow.AddDays(365).ToUnixTimeSeconds();
    var invoicePaidEvent = $$"""
      {
        "id": "evt_paid_int_{{Guid.NewGuid():N}}",
        "type": "invoice.paid",
        "data": {
          "object": {
            "id": "in_paid_int_01",
            "customer": "{{custId}}",
            "parent": { "subscription_details": { "subscription": "{{subId}}" } },
            "lines": {
              "data": [
                {
                  "period": { "end": {{renewedPeriodEnd}} },
                  "pricing": { "price_details": { "price": "price_int_anual" } }
                }
              ]
            }
          }
        }
      }
      """;

    Assert.Equal(HttpStatusCode.OK, (await SendSignedStripeWebhookAsync(invoicePaidEvent)).StatusCode);
    var recoveredSub = await _client.GetFromJsonAsync<CurrentSubscriptionResponse>("/assinaturas/atual");
    Assert.Equal("Active", recoveredSub!.Status);
    Assert.Equal("liturg_anual", recoveredSub.PlanCode);

    // Transição Active -> Canceled (cancel_at_period_end = true mantém acesso até fim do ciclo).
    var cancelScheduledEvent = $$"""
      {
        "id": "evt_cancel_int_{{Guid.NewGuid():N}}",
        "type": "customer.subscription.updated",
        "data": {
          "object": {
            "id": "{{subId}}",
            "customer": "{{custId}}",
            "status": "active",
            "cancel_at_period_end": true,
            "items": { "data": [ { "current_period_end": {{renewedPeriodEnd}} } ] }
          }
        }
      }
      """;

    Assert.Equal(HttpStatusCode.OK, (await SendSignedStripeWebhookAsync(cancelScheduledEvent)).StatusCode);
    var canceledSub = await _client.GetFromJsonAsync<CurrentSubscriptionResponse>("/assinaturas/atual");
    Assert.Equal("Canceled", canceledSub!.Status);
    Assert.True(canceledSub.HasActiveAccess);

    // Transição Canceled -> Expired (customer.subscription.deleted encerra acesso imediatamente).
    var deletedEvent = $$"""
      {
        "id": "evt_del_int_{{Guid.NewGuid():N}}",
        "type": "customer.subscription.deleted",
        "data": {
          "object": {
            "id": "{{subId}}",
            "customer": "{{custId}}",
            "status": "canceled",
            "items": { "data": [ { "current_period_end": {{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}} } ] }
          }
        }
      }
      """;

    Assert.Equal(HttpStatusCode.OK, (await SendSignedStripeWebhookAsync(deletedEvent)).StatusCode);
    Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/assinaturas/acesso")).StatusCode);

    // Cenário B: Evento fora de ordem (invoice.paid chegando antes de checkout.session.completed)
    // resolvendo o usuário via BillingCustomer já persistido, seguido por charge.dispute.created.
    var subOutOfOrder = $"sub_ooo_int_{Guid.NewGuid():N}";
    var oooPaidEvent = $$"""
      {
        "id": "evt_ooo_int_{{Guid.NewGuid():N}}",
        "type": "invoice.paid",
        "data": {
          "object": {
            "id": "in_ooo_int_01",
            "customer": "{{custId}}",
            "parent": { "subscription_details": { "subscription": "{{subOutOfOrder}}" } },
            "lines": {
              "data": [
                {
                  "period": { "end": {{DateTimeOffset.UtcNow.AddDays(30).ToUnixTimeSeconds()}} },
                  "pricing": { "price_details": { "price": "price_int_mensal" } }
                }
              ]
            }
          }
        }
      }
      """;

    Assert.Equal(HttpStatusCode.OK, (await SendSignedStripeWebhookAsync(oooPaidEvent)).StatusCode);
    Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/assinaturas/acesso")).StatusCode);

    // Disputa (charge.dispute.created) resolvida pelo enricher revoga imediatamente -> 403 Forbidden.
    _factory.WebhookEnricherState.Next = Result.Success(new ResolvedWebhookChargeContext(
      ExternalSubscriptionId.Create(subOutOfOrder).Value,
      ExternalCustomerId.Create(custId).Value));

    var disputeEvent = $$"""
      {
        "id": "evt_dp_int_{{Guid.NewGuid():N}}",
        "type": "charge.dispute.created",
        "data": {
          "object": {
            "id": "dp_int_01",
            "charge": "ch_int_disputed_01"
          }
        }
      }
      """;

    Assert.Equal(HttpStatusCode.OK, (await SendSignedStripeWebhookAsync(disputeEvent)).StatusCode);
    Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/assinaturas/acesso")).StatusCode);
  }

  [Fact]
  public async Task Customer_portal_endpoint_validates_return_path_missing_customer_manual_subscription_and_opens_portal()
  {
    var (userId, token) = await RegisterAndGetUserAsync();
    _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    // 1. Open Redirect em returnPath é bloqueado com 400 Bad Request.
    var badRedirect = await _client.PostAsJsonAsync(
      "/assinaturas/portal",
      new CreatePortalSessionRequest("https://evil.example/conta"));
    Assert.Equal(HttpStatusCode.BadRequest, badRedirect.StatusCode);

    // 2. Usuário sem BillingCustomer Stripe recebe 404 Not Found.
    var notFound = await _client.PostAsJsonAsync(
      "/assinaturas/portal",
      new CreatePortalSessionRequest("/conta"));
    Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);

    // 3. Usuário com assinatura Manual (cortesia) recebe 422 Unprocessable Entity.
    var (manualUserId, manualToken) = await RegisterAndGetUserAsync();
    using (var scope = _factory.Services.CreateScope())
    {
      var repo = scope.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
      var manualSub = Subscription.Create(
        manualUserId,
        PlanCode.Create("liturg_cortesia").Value,
        SubscriptionStatus.Active,
        SubscriptionProvider.Manual,
        ExternalSubscriptionId.Create($"manual_{manualUserId:N}").Value,
        SubscriptionPeriod.Create(DateTimeOffset.UtcNow.AddDays(30)).Value,
        DateTimeOffset.UtcNow).Value;
      Assert.True((await repo.UpsertAsync(manualSub)).IsSuccess);
    }

    _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", manualToken);
    var manualPortal = await _client.PostAsJsonAsync(
      "/assinaturas/portal",
      new CreatePortalSessionRequest("/conta"));
    Assert.Equal(HttpStatusCode.UnprocessableEntity, manualPortal.StatusCode);

    // 4. Assinante Stripe com BillingCustomer persistido recebe 200 OK com portalUrl.
    _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    var checkoutResponse = await _client.PostAsJsonAsync(
      "/assinaturas/checkout",
      new CreateCheckoutSessionRequest("liturg_mensal", "/conta"));
    Assert.Equal(HttpStatusCode.OK, checkoutResponse.StatusCode);

    var portalResponse = await _client.PostAsJsonAsync(
      "/assinaturas/portal",
      new CreatePortalSessionRequest("/conta"));
    Assert.Equal(HttpStatusCode.OK, portalResponse.StatusCode);

    var portal = await portalResponse.Content.ReadFromJsonAsync<CreatePortalSessionResponse>();
    Assert.NotNull(portal);
    Assert.Equal($"https://billing.stripe.com/p/session/cus_int_{userId:N}", portal!.PortalUrl);
    Assert.NotNull(_factory.PortalState.LastRequest);
    Assert.Equal($"cus_int_{userId:N}", _factory.PortalState.LastRequest!.ExternalCustomerId.Value);
    Assert.Equal("/conta", _factory.PortalState.LastRequest.ReturnPath);
  }

  [Fact]
  public async Task OpenApi_document_exposes_subscriptions_routes()
  {
    var openApiJson = await _client.GetStringAsync("/openapi/v1.json");

    Assert.Contains("/assinaturas/planos", openApiJson, StringComparison.Ordinal);
    Assert.Contains("/assinaturas/checkout", openApiJson, StringComparison.Ordinal);
    Assert.Contains("/assinaturas/portal", openApiJson, StringComparison.Ordinal);
    Assert.Contains("/assinaturas/atual", openApiJson, StringComparison.Ordinal);
    Assert.Contains("/assinaturas/recibos/verificar", openApiJson, StringComparison.Ordinal);
    Assert.Contains("/assinaturas/acesso", openApiJson, StringComparison.Ordinal);
    Assert.Contains("/assinaturas/webhooks/{provedor}", openApiJson, StringComparison.Ordinal);
  }

  private async Task<HttpResponseMessage> SendSignedStripeWebhookAsync(string payload)
  {
    var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    var signature = ConfiguredSubscriptionWebhookVerifier.ComputeHmacSha256Hex(
      LiturgWebApplicationFactory.IntegrationStripeWebhookSecret,
      $"{ts}.{payload}");

    using var request = new HttpRequestMessage(HttpMethod.Post, "/assinaturas/webhooks/stripe")
    {
      Content = new StringContent(payload, Encoding.UTF8, "application/json")
    };
    request.Headers.Add("Stripe-Signature", $"t={ts},v1={signature}");

    return await _client.SendAsync(request);
  }

  private async Task<string> RegisterAndGetAccessTokenAsync()
  {
    var (_, token) = await RegisterAndGetUserAsync();
    return token;
  }

  private async Task<(Guid UserId, string AccessToken)> RegisterAndGetUserAsync()
  {
    var email = $"assinante-{Guid.NewGuid():N}@liturg.test";
    var response = await _client.PostAsJsonAsync(
      "/conta/cadastro",
      new { email, password = "SenhaForte!123", displayName = "Fiel Teste" });

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    var accessToken = doc.RootElement.GetProperty("accessToken").GetString()!;
    var jwtPayloadSegment = accessToken.Split('.')[1];
    var paddedPayload = jwtPayloadSegment.Replace('-', '+').Replace('_', '/');
    paddedPayload = paddedPayload.PadRight(paddedPayload.Length + ((4 - (paddedPayload.Length % 4)) % 4), '=');
    using var jwtDoc = JsonDocument.Parse(Convert.FromBase64String(paddedPayload));
    var userId = Guid.Parse(jwtDoc.RootElement.GetProperty("sub").GetString()!);
    return (userId, accessToken);
  }
}
