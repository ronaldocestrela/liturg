using System.Net;
using System.Text;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Liturg.SharedKernel;
using Liturg.Web.Client.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Testes unitários de <see cref="WebSubscriptionPurchaseClient"/> (Fase 5 — Checkout dinâmico Stripe).
/// </summary>
public sealed class WebSubscriptionPurchaseClientTests
{
  [Fact]
  public async Task StartSubscriptionAsync_cria_checkout_dinamico_e_redireciona_navegador()
  {
    Uri? capturedUri = null;
    string? capturedBody = null;
    string? capturedAuth = null;

    using var handler = new StubHttpMessageHandler(async (req, ct) =>
    {
      capturedUri = req.RequestUri;
      capturedAuth = req.Headers.Authorization?.ToString();
      capturedBody = req.Content is null ? null : await req.Content.ReadAsStringAsync(ct);

      return new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent(
          """{"checkoutUrl":"https://checkout.stripe.com/c/pay/cs_test_001","sessionId":"cs_test_001","provider":"stripe"}""",
          Encoding.UTF8,
          "application/json")
      };
    });

    var nav = new RecordingNavigationManager("https://liturg.app/assistente");
    var api = CreateApiClient(handler, accessToken: "jwt-fiel");
    var sut = new WebSubscriptionPurchaseClient(nav, api);

    Assert.True(sut.IsSupported);
    Assert.True(sut.UsesServerPlanCatalog);

    var result = await sut.StartSubscriptionAsync("liturg_anual", "/assistente", CancellationToken.None);

    Assert.True(result.IsSuccess);
    Assert.Equal(SubscriptionPurchaseOutcomeKind.RedirectedToCheckout, result.Value.Kind);
    Assert.Equal("stripe", result.Value.Provider);
    Assert.Equal("/assinaturas/checkout", capturedUri?.AbsolutePath);
    Assert.Equal("Bearer jwt-fiel", capturedAuth);
    Assert.Contains("liturg_anual", capturedBody!, StringComparison.Ordinal);
    Assert.Contains("/assistente", capturedBody!, StringComparison.Ordinal);
    Assert.Equal("https://checkout.stripe.com/c/pay/cs_test_001", nav.LastNavigatedUri);
    Assert.True(nav.LastForceLoad);
  }

  [Fact]
  public async Task StartSubscriptionAsync_sem_planCode_retorna_erro_de_validacao_sem_chamar_http()
  {
    using var handler = new StubHttpMessageHandler((_, _) =>
      throw new InvalidOperationException("Não deveria chamar HTTP sem planCode."));

    var nav = new RecordingNavigationManager("https://liturg.app/assistente");
    var api = CreateApiClient(handler, accessToken: "jwt-fiel");
    var sut = new WebSubscriptionPurchaseClient(nav, api);

    var result = await sut.StartSubscriptionAsync(" ", "/assistente", CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal("subscriptions.plan_required", result.Error.Code);
    Assert.Equal(ErrorType.Validation, result.Error.ErrorType);
    Assert.Null(nav.LastNavigatedUri);
  }

  [Fact]
  public async Task StartSubscriptionAsync_propaga_conflito_quando_usuario_ja_possui_assinatura_ativa()
  {
    using var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict)
    {
      Content = new StringContent(
        """{"title":"Você já possui uma assinatura ativa. Use o Portal do Assinante para gerenciar seu plano.","code":"subscriptions.already_active","errorType":"Conflict"}""",
        Encoding.UTF8,
        "application/problem+json")
    }));

    var nav = new RecordingNavigationManager("https://liturg.app/assistente");
    var api = CreateApiClient(handler, accessToken: "jwt-fiel");
    var sut = new WebSubscriptionPurchaseClient(nav, api);

    var result = await sut.StartSubscriptionAsync("liturg_mensal", "/assistente", CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal("subscriptions.already_active", result.Error.Code);
    Assert.Equal(ErrorType.Conflict, result.Error.ErrorType);
    Assert.Null(nav.LastNavigatedUri);
  }

  private static SubscriptionsApiClient CreateApiClient(HttpMessageHandler handler, string? accessToken)
  {
    var config = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = "https://api.liturg.test" })
      .Build();
    return new SubscriptionsApiClient(new HttpClient(handler), config, new FakeSessionStore(accessToken));
  }

  private sealed class RecordingNavigationManager : NavigationManager
  {
    public RecordingNavigationManager(string uri)
    {
      Initialize("https://liturg.app/", uri);
    }

    public string? LastNavigatedUri { get; private set; }
    public bool LastForceLoad { get; private set; }

    protected override void NavigateToCore(string uri, NavigationOptions options)
    {
      LastNavigatedUri = uri;
      LastForceLoad = options.ForceLoad;
    }
  }

  private sealed class StubHttpMessageHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
      responder(request, cancellationToken);
  }

  private sealed class FakeSessionStore(string? token) : IAccountSessionStore
  {
    public string? AccessToken { get; private set; } = token;
    public string? RefreshToken => null;
    public string? Email => IsAuthenticated ? "fiel@liturg.app" : null;
    public string? DisplayName => IsAuthenticated ? "Fiel" : null;
    public bool IsAuthenticated => !string.IsNullOrEmpty(AccessToken);
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveSessionAsync(string accessToken, string refreshToken, string email, string displayName) => Task.CompletedTask;
    public Task ClearAsync() => Task.CompletedTask;
    public Task UpdateAccessAsync(string accessToken, string refreshToken) => Task.CompletedTask;
  }
}
