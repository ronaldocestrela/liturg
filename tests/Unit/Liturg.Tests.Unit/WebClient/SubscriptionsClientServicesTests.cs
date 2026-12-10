using System.Net;
using System.Net.Http.Json;
using System.Text;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Liturg.Client.Shared.Services;
using Liturg.SharedKernel;
using Microsoft.Extensions.Configuration;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Testes unitários de <see cref="SubscriptionsApiClient"/> e <see cref="SubscriptionStateService"/> (Fase 4).
/// </summary>
public sealed class SubscriptionsClientServicesTests
{
  [Fact]
  public async Task GetCurrentAsync_retorna_assinatura_ativa_e_envia_bearer()
  {
    string? authHeader = null;
    using var handler = new StubHttpMessageHandler((req, _) =>
    {
      authHeader = req.Headers.Authorization?.ToString();
      Assert.Equal("/assinaturas/atual", req.RequestUri?.AbsolutePath);
      return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = JsonContent.Create(new CurrentSubscriptionJson(
          HasActiveAccess: true,
          Status: "Active",
          Provider: "Stripe",
          PlanCode: "liturg-mensal",
          CurrentPeriodEndUtc: DateTimeOffset.UtcNow.AddDays(30),
          UpdatedAtUtc: DateTimeOffset.UtcNow))
      });
    });

    var client = CreateSubscriptionsClient(handler, accessToken: "jwt-token-123");
    var result = await client.GetCurrentAsync(CancellationToken.None);

    Assert.True(result.IsSuccess);
    Assert.True(result.Value.HasActiveAccess);
    Assert.Equal("liturg-mensal", result.Value.PlanCode);
    Assert.Equal("Bearer jwt-token-123", authHeader);
  }

  [Fact]
  public async Task GetCurrentAsync_em_falha_de_rede_retorna_erro_offline_sem_excecao()
  {
    using var handler = new StubHttpMessageHandler((_, _) => throw new HttpRequestException("sem rede"));
    var client = CreateSubscriptionsClient(handler, accessToken: "jwt-token-123");

    var result = await client.GetCurrentAsync(CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal("subscriptions.offline", result.Error.Code);
    Assert.Equal(ErrorType.ExternalFailure, result.Error.ErrorType);
  }

  [Fact]
  public async Task VerifyReceiptAsync_envia_payload_e_atualiza_estado_no_SubscriptionStateService()
  {
    using var handler = new StubHttpMessageHandler((req, _) =>
    {
      Assert.Equal(HttpMethod.Post, req.Method);
      Assert.Equal("/assinaturas/recibos/verificar", req.RequestUri?.AbsolutePath);
      return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = JsonContent.Create(new CurrentSubscriptionJson(
          HasActiveAccess: true,
          Status: "Active",
          Provider: "GooglePlay",
          PlanCode: "liturg-anual",
          CurrentPeriodEndUtc: DateTimeOffset.UtcNow.AddDays(365),
          UpdatedAtUtc: DateTimeOffset.UtcNow))
      });
    });

    var purchase = new StubPurchaseClient(
      isSupported: true,
      startResult: Result.Success(new SubscriptionPurchaseOutcome(
        SubscriptionPurchaseOutcomeKind.ReceiptAcquired,
        "google-play",
        "purchase-token-xyz",
        "liturg_anual")));

    var (state, _) = CreateStateService(handler, purchase, authenticated: true);
    var outcome = await state.StartPurchaseAsync(CancellationToken.None);

    Assert.True(outcome.IsSuccess);
    Assert.Equal(SubscriptionPurchaseOutcomeKind.ReceiptAcquired, outcome.Value);
    Assert.True(state.HasActiveAccess);
    Assert.Equal("liturg-anual", state.PlanCode);
  }

  [Fact]
  public async Task MarkAccessRevoked_desativa_acesso_imediatamente_apos_403_do_backend()
  {
    using var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
    {
      Content = new StringContent(
        """{"hasActiveAccess":true,"status":"Active","provider":"Stripe","planCode":"mensal"}""",
        Encoding.UTF8,
        "application/json")
    }));

    var (state, _) = CreateStateService(handler, new StubPurchaseClient(true), authenticated: true);
    await state.RefreshAsync(CancellationToken.None);
    Assert.True(state.HasActiveAccess);

    state.MarkAccessRevoked();

    Assert.False(state.HasActiveAccess);
    Assert.True(state.IsLoaded);
  }

  [Fact]
  public async Task GetCurrentAsync_com_json_invalido_retorna_erro_previsivel_sem_excecao()
  {
    using var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
    {
      Content = new StringContent("<html><body>Fallback</body></html>", Encoding.UTF8, "text/html")
    }));

    var client = CreateSubscriptionsClient(handler, accessToken: "jwt-token-123");
    var result = await client.GetCurrentAsync(CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal("subscriptions.invalid_response", result.Error.Code);
    Assert.Equal(ErrorType.ExternalFailure, result.Error.ErrorType);
  }

  [Fact]
  public async Task RefreshAsync_em_erro_500_marca_IsLoaded_e_registra_LastError_sem_travar_loading()
  {
    using var handler = new StubHttpMessageHandler((_, _) =>
      Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)));

    var (state, _) = CreateStateService(handler, new StubPurchaseClient(true), authenticated: true);
    var result = await state.RefreshAsync(CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.True(state.IsLoaded);
    Assert.False(state.IsOffline);
    Assert.False(state.HasActiveAccess);
    Assert.NotNull(state.LastError);
    Assert.Equal("subscriptions.unavailable", state.LastError.Value.Code);
  }

  [Fact]
  public async Task RefreshAsync_concorrente_dispara_apenas_uma_requisicao_http()
  {
    var requestCount = 0;
    var requestStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var allowResponse = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    using var handler = new StubHttpMessageHandler(async (_, _) =>
    {
      Interlocked.Increment(ref requestCount);
      requestStarted.TrySetResult();
      await allowResponse.Task;
      return new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent(
          """{"hasActiveAccess":true,"status":"Active","provider":"Stripe","planCode":"mensal"}""",
          Encoding.UTF8,
          "application/json")
      };
    });

    var (state, _) = CreateStateService(handler, new StubPurchaseClient(true), authenticated: true);
    var first = state.RefreshAsync(CancellationToken.None);
    await requestStarted.Task;
    var second = state.RefreshAsync(CancellationToken.None);

    allowResponse.SetResult();
    var results = await Task.WhenAll(first, second);

    Assert.Equal(1, requestCount);
    Assert.All(results, r => Assert.True(r.IsSuccess));
    Assert.True(state.IsLoaded);
    Assert.True(state.HasActiveAccess);
  }

  [Fact]
  public async Task VerifyReceiptAndRefreshAsync_em_falha_nao_deixa_IsLoaded_falso()
  {
    using var handler = new StubHttpMessageHandler((req, _) =>
    {
      if (req.RequestUri?.AbsolutePath == "/assinaturas/recibos/verificar")
      {
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest));
      }

      return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent(
          """{"hasActiveAccess":false,"status":null,"provider":null,"planCode":null}""",
          Encoding.UTF8,
          "application/json")
      });
    });

    var (state, _) = CreateStateService(handler, new StubPurchaseClient(true), authenticated: true);
    var result = await state.VerifyReceiptAndRefreshAsync("stripe", "cs_invalid", null, CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.True(state.IsLoaded);
    Assert.False(state.HasActiveAccess);
  }

  [Fact]
  public async Task CreatePortalSessionAsync_envia_post_autenticado_e_retorna_url_do_portal()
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
          """{"portalUrl":"https://billing.stripe.com/p/session/web_001"}""",
          Encoding.UTF8,
          "application/json")
      };
    });

    var (state, _) = CreateStateService(handler, new StubPurchaseClient(true), authenticated: true);
    var result = await state.CreatePortalSessionAsync("/conta", CancellationToken.None);

    Assert.True(result.IsSuccess);
    Assert.Equal("https://billing.stripe.com/p/session/web_001", result.Value);
    Assert.Equal("/assinaturas/portal", capturedUri?.AbsolutePath);
    Assert.Equal("Bearer jwt-token", capturedAuth);
    Assert.NotNull(capturedBody);
    Assert.Contains("\"/conta\"", capturedBody!, StringComparison.Ordinal);
  }

  [Fact]
  public async Task CreatePortalSessionAsync_propaga_problem_details_quando_portal_indisponivel()
  {
    using var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.UnprocessableEntity)
    {
      Content = new StringContent(
        """{"title":"O portal de autogestão online está disponível apenas para assinaturas contratadas pela Web (Stripe).","code":"subscriptions.portal_not_available_for_provider","errorType":"Conflict"}""",
        Encoding.UTF8,
        "application/problem+json")
    }));

    var (state, _) = CreateStateService(handler, new StubPurchaseClient(true), authenticated: true);
    var result = await state.CreatePortalSessionAsync("/conta", CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal("subscriptions.portal_not_available_for_provider", result.Error.Code);
    Assert.Equal(ErrorType.Conflict, result.Error.ErrorType);
  }

  [Fact]
  public async Task GetPlansAsync_retorna_catalogo_publico_sem_exigir_autenticacao()
  {
    using var handler = new StubHttpMessageHandler((req, _) =>
    {
      Assert.Equal(HttpMethod.Get, req.Method);
      Assert.Equal("/assinaturas/planos", req.RequestUri?.AbsolutePath);
      Assert.Null(req.Headers.Authorization);
      return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent(
          """{"isWebCheckoutEnabled":true,"provider":"stripe","plans":[{"planCode":"liturg_mensal","displayName":"LITURG Mensal","billingInterval":"month","amountCents":1490,"currency":"BRL","formattedPrice":"R$ 14,90","trialDays":0,"isHighlighted":false},{"planCode":"liturg_anual","displayName":"LITURG Anual","billingInterval":"year","amountCents":14280,"currency":"BRL","formattedPrice":"R$ 142,80","trialDays":7,"isHighlighted":true}]}""",
          Encoding.UTF8,
          "application/json")
      });
    });

    var client = CreateSubscriptionsClient(handler, accessToken: null);
    var result = await client.GetPlansAsync(CancellationToken.None);

    Assert.True(result.IsSuccess);
    Assert.True(result.Value.IsWebCheckoutEnabled);
    Assert.Equal("stripe", result.Value.Provider);
    Assert.Equal(2, result.Value.Plans.Count);
    Assert.Equal("liturg_anual", result.Value.Plans[1].PlanCode);
  }

  [Fact]
  public async Task CreateCheckoutSessionAsync_envia_planCode_e_returnPath_com_bearer()
  {
    string? capturedBody = null;
    string? capturedAuth = null;
    using var handler = new StubHttpMessageHandler(async (req, ct) =>
    {
      Assert.Equal(HttpMethod.Post, req.Method);
      Assert.Equal("/assinaturas/checkout", req.RequestUri?.AbsolutePath);
      capturedAuth = req.Headers.Authorization?.ToString();
      capturedBody = req.Content is null ? null : await req.Content.ReadAsStringAsync(ct);

      return new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent(
          """{"checkoutUrl":"https://checkout.stripe.com/c/pay/cs_123","sessionId":"cs_123","provider":"stripe"}""",
          Encoding.UTF8,
          "application/json")
      };
    });

    var client = CreateSubscriptionsClient(handler, accessToken: "jwt-123");
    var result = await client.CreateCheckoutSessionAsync("liturg_mensal", "/assistente", CancellationToken.None);

    Assert.True(result.IsSuccess);
    Assert.Equal("https://checkout.stripe.com/c/pay/cs_123", result.Value.CheckoutUrl);
    Assert.Equal("cs_123", result.Value.SessionId);
    Assert.Equal("Bearer jwt-123", capturedAuth);
    Assert.Contains("liturg_mensal", capturedBody!, StringComparison.Ordinal);
    Assert.Contains("/assistente", capturedBody!, StringComparison.Ordinal);
  }

  [Fact]
  public async Task LoadPlansAsync_atualiza_Plans_e_CanStartSubscription_conforme_servidor()
  {
    using var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
    {
      Content = new StringContent(
        """{"isWebCheckoutEnabled":false,"provider":"stripe","plans":[]}""",
        Encoding.UTF8,
        "application/json")
    }));

    var purchase = new StubPurchaseClient(isSupported: true, usesServerPlanCatalog: true);
    var (state, _) = CreateStateService(handler, purchase, authenticated: true);

    var result = await state.LoadPlansAsync(CancellationToken.None);

    Assert.True(result.IsSuccess);
    Assert.True(state.IsPlansLoaded);
    Assert.False(state.IsWebCheckoutEnabled);
    Assert.False(state.CanStartSubscription);
  }

  [Fact]
  public async Task StartPurchaseAsync_repassa_planCode_e_returnPath_ao_purchaseClient()
  {
    using var handler = new StubHttpMessageHandler((_, _) =>
      Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));

    var purchase = new StubPurchaseClient(isSupported: true, usesServerPlanCatalog: true);
    var (state, _) = CreateStateService(handler, purchase, authenticated: true);

    var outcome = await state.StartPurchaseAsync("liturg_anual", "/assistente", CancellationToken.None);

    Assert.True(outcome.IsSuccess);
    Assert.Equal("liturg_anual", purchase.LastPlanCode);
    Assert.Equal("/assistente", purchase.LastReturnPath);
  }

  [Fact]
  public async Task CreatePortalSessionAsync_sem_autenticacao_retorna_unauthorized()
  {
    using var handler = new StubHttpMessageHandler((_, _) => throw new InvalidOperationException("Não deveria chamar HTTP."));
    var (state, _) = CreateStateService(handler, new StubPurchaseClient(true), authenticated: false);

    var result = await state.CreatePortalSessionAsync("/conta", CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.Unauthorized, result.Error.ErrorType);
  }

  private static SubscriptionsApiClient CreateSubscriptionsClient(HttpMessageHandler handler, string? accessToken)
  {
    var config = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = "https://api.liturg.test" })
      .Build();
    var store = new FakeSessionStore(accessToken);
    return new SubscriptionsApiClient(new HttpClient(handler), config, store);
  }

  private static (SubscriptionStateService State, FakeSessionStore Store) CreateStateService(
    HttpMessageHandler handler,
    ISubscriptionPurchaseClient purchaseClient,
    bool authenticated)
  {
    var config = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = "https://api.liturg.test" })
      .Build();
    var store = new FakeSessionStore(authenticated ? "jwt-token" : null);
    var http = new HttpClient(handler);
    var accountApi = new AccountApiClient(http, config, store);
    var sync = new AccountSyncService(
      store,
      accountApi,
      new DummyFavoritesStore(),
      new DummyPreferencesStore(),
      new DummyCompletionsStore());
    var accountSession = new AccountSessionService(store, accountApi, sync, new DummyExternalAuthClient());
    var subsApi = new SubscriptionsApiClient(http, config, store);
    return (new SubscriptionStateService(accountSession, subsApi, purchaseClient), store);
  }

  private sealed class StubHttpMessageHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
      responder(request, cancellationToken);
  }

  private sealed class StubPurchaseClient(
    bool isSupported,
    Result<SubscriptionPurchaseOutcome>? startResult = null,
    Result<SubscriptionPurchaseOutcome>? restoreResult = null,
    bool usesServerPlanCatalog = false) : ISubscriptionPurchaseClient
  {
    public bool IsSupported { get; } = isSupported;
    public bool UsesServerPlanCatalog { get; } = usesServerPlanCatalog;
    public string? LastPlanCode { get; private set; }
    public string? LastReturnPath { get; private set; }

    public Task<Result<SubscriptionPurchaseOutcome>> StartSubscriptionAsync(
      string? planCode,
      string? returnPath,
      CancellationToken ct)
    {
      LastPlanCode = planCode;
      LastReturnPath = returnPath;
      return Task.FromResult(startResult ?? Result.Success(new SubscriptionPurchaseOutcome(
        SubscriptionPurchaseOutcomeKind.RedirectedToCheckout,
        "stripe")));
    }

    public Task<Result<SubscriptionPurchaseOutcome>> RestoreSubscriptionAsync(CancellationToken ct) =>
      Task.FromResult(restoreResult ?? Result.Failure<SubscriptionPurchaseOutcome>(new Error(
        "subscriptions.restore_unsupported",
        "Sem recibo local.",
        ErrorType.NotFound)));
  }

  private sealed class FakeSessionStore(string? token) : IAccountSessionStore
  {
    public string? AccessToken { get; private set; } = token;
    public string? RefreshToken { get; private set; }
    public string? Email => IsAuthenticated ? "fiel@liturg.app" : null;
    public string? DisplayName => IsAuthenticated ? "Fiel" : null;
    public bool IsAuthenticated => !string.IsNullOrEmpty(AccessToken);
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveSessionAsync(string accessToken, string refreshToken, string email, string displayName)
    {
      AccessToken = accessToken;
      return Task.CompletedTask;
    }
    public Task ClearAsync()
    {
      AccessToken = null;
      return Task.CompletedTask;
    }
    public Task UpdateAccessAsync(string accessToken, string refreshToken)
    {
      AccessToken = accessToken;
      return Task.CompletedTask;
    }
  }

  private sealed class DummyExternalAuthClient : IExternalAuthProviderClient
  {
    public Task<Result<string>> AcquireIdTokenAsync(string provider, string clientId, CancellationToken ct) =>
      Task.FromResult(Result.Failure<string>(new Error("noop", "noop", ErrorType.ExternalFailure)));
  }

  private sealed class DummyFavoritesStore : IFavoritesStore
  {
    public long Version => 0;
    public IReadOnlyList<string> PrayerIds => [];
    public Task LoadAsync() => Task.CompletedTask;
    public bool IsFavorite(string prayerId) => false;
    public Task ToggleAsync(string prayerId) => Task.CompletedTask;
    public Task ApplyRemoteAsync(long version, IReadOnlyList<string> prayerIds) => Task.CompletedTask;
    public Task SetVersionAsync(long version) => Task.CompletedTask;
  }

  private sealed class DummyPreferencesStore : IUserPreferencesStore
  {
    public decimal ReadingScale => 1.0m;
    public Liturg.UI.Razor.Theme.LiturgAppearance Appearance => Liturg.UI.Razor.Theme.LiturgAppearance.Pergaminho;
    public bool HapticsEnabled => false;
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveAsync(decimal scale, Liturg.UI.Razor.Theme.LiturgAppearance appearance, bool hapticsEnabled) => Task.CompletedTask;
  }

  private sealed class DummyCompletionsStore : IRosaryCompletionStore
  {
    public long Version => 0;
    public IReadOnlyList<LocalRosaryCompletion> Entries => [];
    public Task LoadAsync() => Task.CompletedTask;
    public Task AddAsync(LocalRosaryCompletion entry) => Task.CompletedTask;
    public Task MergeRemoteAsync(long version, IReadOnlyList<LocalRosaryCompletion> remoteEntries) => Task.CompletedTask;
  }
}
