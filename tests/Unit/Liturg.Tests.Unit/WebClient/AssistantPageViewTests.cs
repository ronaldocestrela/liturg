using System.Net;
using System.Text;
using Bunit;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Liturg.Client.Shared.Pages;
using Liturg.Client.Shared.Services;
using Liturg.SharedKernel;
using Liturg.UI.Razor.Theme;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Testes de integração de componente (bUnit) para <see cref="AssistantPageView"/>,
/// cobrindo restauração assíncrona de sessão e recuperação de falhas ao consultar a assinatura.
/// </summary>
public sealed class AssistantPageViewTests
{
  [Fact]
  public void Ao_restaurar_sessao_assincronamente_sai_de_loading_e_carrega_chat_ativo()
  {
    var allowSessionLoad = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var store = new DelayedAuthSessionStore(allowSessionLoad, tokenAfterLoad: "jwt-ativo");

    using var handler = new StubHttpMessageHandler((req, _) =>
    {
      var path = req.RequestUri?.AbsolutePath ?? string.Empty;
      if (path == "/assinaturas/atual")
      {
        return Task.FromResult(JsonResponse(
          """{"hasActiveAccess":true,"status":"Active","provider":"Stripe","planCode":"mensal"}"""));
      }

      if (path == "/api/v1/assistant/sessions")
      {
        return Task.FromResult(JsonResponse("[]"));
      }

      if (path.EndsWith("/conta/terco/conclusoes", StringComparison.Ordinal))
      {
        return Task.FromResult(JsonResponse("""{"version":1,"entries":[]}"""));
      }

      if (path.EndsWith("/conta/preferencias", StringComparison.Ordinal))
      {
        return Task.FromResult(JsonResponse("""{"version":1,"appearance":"pergaminho","readingScale":1.0}"""));
      }

      return Task.FromResult(JsonResponse("""{"version":1,"prayerIds":[]}"""));
    });

    using var ctx = CreateContext(store, handler);
    var cut = ctx.Render<AssistantPageView>();

    allowSessionLoad.SetResult();

    cut.WaitForAssertion(() =>
    {
      Assert.NotNull(cut.Find("[data-assistant-chat=\"true\"]"));
    });
  }

  [Fact]
  public void Em_erro_500_exibe_estado_erro_e_permite_tentar_novamente()
  {
    var store = new DelayedAuthSessionStore(
      TaskCompletionSourceCompleted(),
      tokenAfterLoad: "jwt-ativo");
    var attempts = 0;

    using var handler = new StubHttpMessageHandler((req, _) =>
    {
      var path = req.RequestUri?.AbsolutePath ?? string.Empty;
      if (path == "/assinaturas/atual")
      {
        var current = Interlocked.Increment(ref attempts);
        if (current == 1)
        {
          return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
        }

        return Task.FromResult(JsonResponse(
          """{"hasActiveAccess":false,"status":null,"provider":null,"planCode":null}"""));
      }

      if (path.EndsWith("/conta/terco/conclusoes", StringComparison.Ordinal))
      {
        return Task.FromResult(JsonResponse("""{"version":1,"entries":[]}"""));
      }

      if (path.EndsWith("/conta/preferencias", StringComparison.Ordinal))
      {
        return Task.FromResult(JsonResponse("""{"version":1,"appearance":"pergaminho","readingScale":1.0}"""));
      }

      return Task.FromResult(JsonResponse("""{"version":1,"prayerIds":[]}"""));
    });

    using var ctx = CreateContext(store, handler);
    var cut = ctx.Render<AssistantPageView>();

    cut.WaitForAssertion(() =>
    {
      Assert.NotNull(cut.Find("[data-assistant-error=\"true\"]"));
    });

    cut.Find("[data-assistant-retry=\"true\"]").Click();

    cut.WaitForAssertion(() =>
    {
      Assert.NotNull(cut.Find("[data-assistant-paywall=\"true\"]"));
    });
  }

  [Fact]
  public void Paywall_carrega_planos_permite_selecionar_anual_e_inicia_checkout_com_planCode()
  {
    var store = new DelayedAuthSessionStore(TaskCompletionSourceCompleted(), tokenAfterLoad: "jwt-ativo");
    var purchase = new DummyPurchaseClient(usesServerPlanCatalog: true);

    using var handler = new StubHttpMessageHandler((req, _) =>
    {
      var path = req.RequestUri?.AbsolutePath ?? string.Empty;
      if (path == "/assinaturas/planos")
      {
        return Task.FromResult(JsonResponse(
          """{"isWebCheckoutEnabled":true,"provider":"stripe","plans":[{"planCode":"liturg_mensal","displayName":"LITURG Mensal","billingInterval":"month","amountCents":1490,"currency":"BRL","formattedPrice":"R$ 14,90","trialDays":0,"isHighlighted":false},{"planCode":"liturg_anual","displayName":"LITURG Anual","billingInterval":"year","amountCents":14280,"currency":"BRL","formattedPrice":"R$ 142,80","trialDays":0,"isHighlighted":true}]}"""));
      }

      if (path == "/assinaturas/atual")
      {
        return Task.FromResult(JsonResponse(
          """{"hasActiveAccess":false,"status":null,"provider":null,"planCode":null}"""));
      }

      return Task.FromResult(DefaultAccountSyncResponse(path));
    });

    using var ctx = CreateContext(store, handler, purchase);
    var cut = ctx.Render<AssistantPageView>();

    cut.WaitForAssertion(() =>
    {
      Assert.NotNull(cut.Find("[data-plan-option=\"liturg_mensal\"]"));
      Assert.NotNull(cut.Find("[data-plan-option=\"liturg_anual\"]"));
      Assert.Contains("Economize 20%", cut.Find("[data-plan-savings=\"liturg_anual\"]").TextContent, StringComparison.Ordinal);
    });

    cut.Find("[data-plan-option=\"liturg_mensal\"]").Click();
    cut.Find("[data-assistant-subscribe-cta=\"true\"]").Click();

    cut.WaitForAssertion(() =>
    {
      Assert.Equal("liturg_mensal", purchase.LastPlanCode);
      Assert.Equal("/assistente", purchase.LastReturnPath);
    });
  }

  [Fact]
  public void Retorno_com_session_id_confirma_assinatura_limpa_url_e_suprime_anuncios()
  {
    var store = new DelayedAuthSessionStore(TaskCompletionSourceCompleted(), tokenAfterLoad: "jwt-ativo");
    var adSuppressed = false;

    using var handler = new StubHttpMessageHandler((req, _) =>
    {
      var path = req.RequestUri?.AbsolutePath ?? string.Empty;
      if (path == "/assinaturas/recibos/verificar")
      {
        return Task.FromResult(JsonResponse(
          """{"hasActiveAccess":true,"status":"Active","provider":"Stripe","planCode":"liturg_anual"}"""));
      }

      if (path == "/api/v1/assistant/sessions")
      {
        return Task.FromResult(JsonResponse("[]"));
      }

      return Task.FromResult(DefaultAccountSyncResponse(path));
    });

    using var ctx = CreateContext(store, handler);
    var nav = ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
    var subState = ctx.Services.GetRequiredService<SubscriptionStateService>();
    subState.Changed += () => adSuppressed = subState.HasActiveAccess;

    nav.NavigateTo("/assistente?session_id=cs_test_confirmado");
    var cut = ctx.Render<AssistantPageView>();

    cut.WaitForAssertion(() =>
    {
      Assert.NotNull(cut.Find("[data-assistant-chat=\"true\"]"));
      Assert.True(adSuppressed);
      Assert.EndsWith("/assistente", nav.Uri, StringComparison.Ordinal);
      Assert.DoesNotContain("session_id", nav.Uri, StringComparison.Ordinal);
    });
  }

  [Fact]
  public void Retorno_com_session_id_pendente_oferece_botao_verificar_novamente_que_ativa_acesso()
  {
    var store = new DelayedAuthSessionStore(TaskCompletionSourceCompleted(), tokenAfterLoad: "jwt-ativo");
    var verifyCalls = 0;

    using var handler = new StubHttpMessageHandler((req, _) =>
    {
      var path = req.RequestUri?.AbsolutePath ?? string.Empty;
      if (path == "/assinaturas/recibos/verificar")
      {
        var attempt = Interlocked.Increment(ref verifyCalls);
        if (attempt == 1)
        {
          return Task.FromResult(JsonResponse(
            """{"hasActiveAccess":false,"status":"Pending","provider":"Stripe","planCode":"liturg_mensal"}"""));
        }

        return Task.FromResult(JsonResponse(
          """{"hasActiveAccess":true,"status":"Active","provider":"Stripe","planCode":"liturg_mensal"}"""));
      }

      if (path == "/api/v1/assistant/sessions")
      {
        return Task.FromResult(JsonResponse("[]"));
      }

      return Task.FromResult(DefaultAccountSyncResponse(path));
    });

    using var ctx = CreateContext(store, handler);
    var nav = ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
    nav.NavigateTo("/assistente?session_id=cs_test_pendente");

    var cut = ctx.Render<AssistantPageView>();

    cut.WaitForAssertion(() =>
    {
      Assert.NotNull(cut.Find("[data-assistant-retry-verification=\"true\"]"));
      Assert.DoesNotContain("session_id", nav.Uri, StringComparison.Ordinal);
    });

    cut.Find("[data-assistant-retry-verification=\"true\"]").Click();

    cut.WaitForAssertion(() =>
    {
      Assert.NotNull(cut.Find("[data-assistant-chat=\"true\"]"));
      Assert.Equal(2, verifyCalls);
    });
  }

  [Fact]
  public void Retorno_com_checkout_canceled_exibe_aviso_discreto_e_limpa_query_string()
  {
    var store = new DelayedAuthSessionStore(TaskCompletionSourceCompleted(), tokenAfterLoad: "jwt-ativo");

    using var handler = new StubHttpMessageHandler((req, _) =>
    {
      var path = req.RequestUri?.AbsolutePath ?? string.Empty;
      if (path == "/assinaturas/atual")
      {
        return Task.FromResult(JsonResponse(
          """{"hasActiveAccess":false,"status":null,"provider":null,"planCode":null}"""));
      }

      return Task.FromResult(DefaultAccountSyncResponse(path));
    });

    using var ctx = CreateContext(store, handler);
    var nav = ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
    nav.NavigateTo("/assistente?checkout=canceled");

    var cut = ctx.Render<AssistantPageView>();

    cut.WaitForAssertion(() =>
    {
      var notice = cut.Find(".assistant-alert-notice");
      Assert.Contains("Assinatura não concluída", notice.TextContent, StringComparison.Ordinal);
      Assert.EndsWith("/assistente", nav.Uri, StringComparison.Ordinal);
      Assert.DoesNotContain("checkout=", nav.Uri, StringComparison.Ordinal);
    });
  }

  private static HttpResponseMessage DefaultAccountSyncResponse(string path)
  {
    if (path.EndsWith("/conta/terco/conclusoes", StringComparison.Ordinal))
    {
      return JsonResponse("""{"version":1,"entries":[]}""");
    }

    if (path.EndsWith("/conta/preferencias", StringComparison.Ordinal))
    {
      return JsonResponse("""{"version":1,"appearance":"pergaminho","readingScale":1.0}""");
    }

    return JsonResponse("""{"version":1,"prayerIds":[]}""");
  }

  private static TaskCompletionSource TaskCompletionSourceCompleted()
  {
    var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    tcs.SetResult();
    return tcs;
  }

  private static HttpResponseMessage JsonResponse(string json) => new(HttpStatusCode.OK)
  {
    Content = new StringContent(json, Encoding.UTF8, "application/json")
  };

  private static BunitContext CreateContext(
    IAccountSessionStore store,
    HttpMessageHandler handler,
    ISubscriptionPurchaseClient? purchaseClient = null)
  {
    var ctx = new BunitContext();
    var config = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = "https://api.liturg.test" })
      .Build();
    var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.liturg.test/") };
    var streamHttp = new AssistantStreamHttpClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.liturg.test/") });
    var accountApi = new AccountApiClient(http, config, store);
    var sync = new AccountSyncService(
      store,
      accountApi,
      new DummyFavoritesStore(),
      new DummyPreferencesStore(),
      new DummyCompletionsStore());
    var accountSession = new AccountSessionService(store, accountApi, sync, new DummyExternalAuthClient());
    var subsApi = new SubscriptionsApiClient(http, config, store);
    var subState = new SubscriptionStateService(accountSession, subsApi, purchaseClient ?? new DummyPurchaseClient());
    var assistantApi = new AssistantApiClient(
      streamHttp,
      config,
      store,
      new NullAssistantStreamRequestConfigurator());
    var chatService = new AssistantChatService(assistantApi, subState);

    ctx.Services.AddSingleton<IConfiguration>(config);
    ctx.Services.AddSingleton(store);
    ctx.Services.AddSingleton(accountSession);
    ctx.Services.AddSingleton(subState);
    ctx.Services.AddSingleton(chatService);
    ctx.Services.AddSingleton(new SettingsPanelService());

    return ctx;
  }

  private sealed class DelayedAuthSessionStore(
    TaskCompletionSource allowLoad,
    string? tokenAfterLoad) : IAccountSessionStore
  {
    public string? AccessToken { get; private set; }
    public string? RefreshToken { get; private set; }
    public string? Email => IsAuthenticated ? "fiel@liturg.app" : null;
    public string? DisplayName => IsAuthenticated ? "Fiel" : null;
    public bool IsAuthenticated => !string.IsNullOrEmpty(AccessToken);

    public async Task LoadAsync()
    {
      await allowLoad.Task;
      AccessToken = tokenAfterLoad;
    }

    public Task SaveSessionAsync(string accessToken, string refreshToken, string email, string displayName)
    {
      AccessToken = accessToken;
      RefreshToken = refreshToken;
      return Task.CompletedTask;
    }

    public Task ClearAsync()
    {
      AccessToken = null;
      RefreshToken = null;
      return Task.CompletedTask;
    }

    public Task UpdateAccessAsync(string accessToken, string refreshToken)
    {
      AccessToken = accessToken;
      RefreshToken = refreshToken;
      return Task.CompletedTask;
    }
  }

  private sealed class StubHttpMessageHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
      responder(request, cancellationToken);
  }

  private sealed class DummyPurchaseClient(bool usesServerPlanCatalog = false) : ISubscriptionPurchaseClient
  {
    public bool IsSupported => true;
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
      return Task.FromResult(Result.Success(new SubscriptionPurchaseOutcome(
        SubscriptionPurchaseOutcomeKind.RedirectedToCheckout,
        "stripe")));
    }

    public Task<Result<SubscriptionPurchaseOutcome>> RestoreSubscriptionAsync(CancellationToken ct) =>
      Task.FromResult(Result.Failure<SubscriptionPurchaseOutcome>(new Error(
        "subscriptions.restore_unsupported",
        "Sem recibo local.",
        ErrorType.NotFound)));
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
    public LiturgAppearance Appearance => LiturgAppearance.Pergaminho;
    public bool HapticsEnabled => false;
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveAsync(decimal scale, LiturgAppearance appearance, bool hapticsEnabled) => Task.CompletedTask;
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
