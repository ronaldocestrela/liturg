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

    Assert.Equal(HttpStatusCode.Unauthorized, currentResponse.StatusCode);
    Assert.Equal(HttpStatusCode.Unauthorized, accessResponse.StatusCode);
    Assert.Equal(HttpStatusCode.Unauthorized, checkoutResponse.StatusCode);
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
  public async Task OpenApi_document_exposes_subscriptions_routes()
  {
    var openApiJson = await _client.GetStringAsync("/openapi/v1.json");

    Assert.Contains("/assinaturas/planos", openApiJson, StringComparison.Ordinal);
    Assert.Contains("/assinaturas/checkout", openApiJson, StringComparison.Ordinal);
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
