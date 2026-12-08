using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Liturg.SharedKernel;
using Liturg.UI.Razor.Theme;
using Microsoft.Extensions.Configuration;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Testes de renovação automática de access token em <c>401 Unauthorized</c> e encerramento de sessão
/// quando o refresh token está expirado ou revogado.
/// </summary>
public sealed class AuthenticatedHttpMessageHandlerTests
{
  /// <summary>
  /// Quando uma requisição autenticada recebe 401, renova o par de tokens e reenvia a requisição
  /// preservando o corpo JSON e as opções da requisição original.
  /// </summary>
  [Fact]
  public async Task SendAsync_refreshes_token_and_retries_authenticated_request_on_401()
  {
    var store = new InMemorySessionStore();
    await store.SaveSessionAsync("expired-acc", "valid-ref", "devoto@liturg.test", "Devoto");

    var refreshCalls = 0;
    string? retriedBody = null;
    string? retriedToken = null;
    object? retriedOption = null;
    var optionKey = new HttpRequestOptionsKey<bool>("liturg.test.option");

    using var refresher = new AccountSessionRefresher(store, CreateConfig());
    using var handler = new AuthenticatedHttpMessageHandler(
      store,
      refresher,
      new AsyncStubHandler(async (req, ct) =>
      {
        var path = req.RequestUri!.AbsolutePath;
        if (path.EndsWith("/conta/atualizar-token", StringComparison.Ordinal))
        {
          refreshCalls++;
          var body = await req.Content!.ReadAsStringAsync(ct);
          Assert.Contains("valid-ref", body, StringComparison.Ordinal);
          return JsonOk("""{"accessToken":"fresh-acc","refreshToken":"fresh-ref","expiresInSeconds":900,"email":"devoto@liturg.test","displayName":"Devoto"}""");
        }

        var token = req.Headers.Authorization?.Parameter;
        if (token == "expired-acc")
        {
          return new HttpResponseMessage(HttpStatusCode.Unauthorized);
        }

        retriedToken = token;
        retriedBody = await req.Content!.ReadAsStringAsync(ct);
        if (req.Options.TryGetValue(optionKey, out var flag))
        {
          retriedOption = flag;
        }

        return JsonOk("""{"version":2,"prayerIds":["pai_nosso"]}""");
      }));

    using var http = new HttpClient(handler);
    using var request = new HttpRequestMessage(HttpMethod.Put, "https://api.liturg.test/conta/favoritos")
    {
      Content = new StringContent("""{"version":1,"prayerIds":["pai_nosso"]}""", Encoding.UTF8, "application/json")
    };
    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "expired-acc");
    request.Options.Set(optionKey, true);

    using var response = await http.SendAsync(request, CancellationToken.None);

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.Equal(1, refreshCalls);
    Assert.Equal("fresh-acc", retriedToken);
    Assert.Equal("""{"version":1,"prayerIds":["pai_nosso"]}""", retriedBody);
    Assert.Equal(true, retriedOption);
    Assert.Equal("fresh-acc", store.AccessToken);
    Assert.Equal("fresh-ref", store.RefreshToken);
    Assert.True(store.IsAuthenticated);
  }

  /// <summary>
  /// Quando o servidor rejeita o refresh token (401/400), limpa a sessão local e notifica o
  /// <see cref="AccountSessionService"/> para atualizar a interface.
  /// </summary>
  [Theory]
  [InlineData(HttpStatusCode.Unauthorized)]
  [InlineData(HttpStatusCode.BadRequest)]
  public async Task SendAsync_clears_session_and_notifies_service_when_refresh_rejected(HttpStatusCode refreshStatus)
  {
    var store = new InMemorySessionStore();
    await store.SaveSessionAsync("expired-acc", "revoked-ref", "devoto@liturg.test", "Devoto");

    var config = CreateConfig();
    using var refresher = new AccountSessionRefresher(store, config);
    using var handler = new AuthenticatedHttpMessageHandler(
      store,
      refresher,
      new AsyncStubHandler((req, _) =>
      {
        var path = req.RequestUri!.AbsolutePath;
        if (path.EndsWith("/conta/atualizar-token", StringComparison.Ordinal))
        {
          return Task.FromResult(new HttpResponseMessage(refreshStatus));
        }

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
      }));

    using var http = new HttpClient(handler);
    var api = new AccountApiClient(http, config, store);
    var sync = new AccountSyncService(
      store,
      api,
      new StubFavoritesStore(),
      new StubPreferencesStore(),
      new StubRosaryCompletionStore());
    using var sessionService = new AccountSessionService(
      store,
      api,
      sync,
      new StubExternalAuthClient(),
      refresher);

    var changedCount = 0;
    sessionService.Changed += () => changedCount++;

    var result = await api.GetFavoritesAsync(CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.Unauthorized, result.Error.ErrorType);
    Assert.False(store.IsAuthenticated);
    Assert.Null(store.AccessToken);
    Assert.Null(store.RefreshToken);
    Assert.Null(store.Email);
    Assert.Equal(1, changedCount);
  }

  /// <summary>
  /// Múltiplas requisições simultâneas com o mesmo token expirado executam apenas uma chamada
  /// de refresh (preservando o refresh token rotativo) e todas reenviam com o novo token.
  /// </summary>
  [Fact]
  public async Task SendAsync_serializes_concurrent_refreshes_for_same_expired_token()
  {
    var store = new InMemorySessionStore();
    await store.SaveSessionAsync("expired-acc", "rot-ref-1", "devoto@liturg.test", "Devoto");

    var refreshCalls = 0;
    var okCalls = 0;

    using var refresher = new AccountSessionRefresher(store, CreateConfig());
    using var handler = new AuthenticatedHttpMessageHandler(
      store,
      refresher,
      new AsyncStubHandler(async (req, ct) =>
      {
        var path = req.RequestUri!.AbsolutePath;
        if (path.EndsWith("/conta/atualizar-token", StringComparison.Ordinal))
        {
          Interlocked.Increment(ref refreshCalls);
          await Task.Delay(30, ct);
          return JsonOk("""{"accessToken":"fresh-acc","refreshToken":"rot-ref-2","expiresInSeconds":900,"email":"devoto@liturg.test","displayName":"Devoto"}""");
        }

        if (req.Headers.Authorization?.Parameter == "expired-acc")
        {
          return new HttpResponseMessage(HttpStatusCode.Unauthorized);
        }

        Assert.Equal("fresh-acc", req.Headers.Authorization?.Parameter);
        Interlocked.Increment(ref okCalls);
        return JsonOk("""{"ok":true}""");
      }));

    using var http = new HttpClient(handler);

    async Task<HttpStatusCode> SendOneAsync(string path)
    {
      using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.liturg.test/{path}");
      req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "expired-acc");
      using var res = await http.SendAsync(req, CancellationToken.None);
      return res.StatusCode;
    }

    var statuses = await Task.WhenAll(
      SendOneAsync("conta/favoritos"),
      SendOneAsync("conta/preferencias"),
      SendOneAsync("assinaturas/atual"));

    Assert.All(statuses, s => Assert.Equal(HttpStatusCode.OK, s));
    Assert.Equal(1, refreshCalls);
    Assert.Equal(3, okCalls);
    Assert.Equal("rot-ref-2", store.RefreshToken);
  }

  /// <summary>
  /// Falha transitória de rede durante o refresh preserva a sessão local (comportamento offline-first).
  /// </summary>
  [Fact]
  public async Task SendAsync_preserves_session_when_refresh_fails_with_network_error()
  {
    var store = new InMemorySessionStore();
    await store.SaveSessionAsync("expired-acc", "valid-ref", "devoto@liturg.test", "Devoto");

    var expiredEventFired = false;
    using var refresher = new AccountSessionRefresher(store, CreateConfig());
    refresher.SessionExpired += () => expiredEventFired = true;

    using var handler = new AuthenticatedHttpMessageHandler(
      store,
      refresher,
      new AsyncStubHandler((req, _) =>
      {
        if (req.RequestUri!.AbsolutePath.EndsWith("/conta/atualizar-token", StringComparison.Ordinal))
        {
          throw new HttpRequestException("Sem rede");
        }

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
      }));

    using var http = new HttpClient(handler);
    using var req = new HttpRequestMessage(HttpMethod.Get, "https://api.liturg.test/conta/favoritos");
    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "expired-acc");

    using var res = await http.SendAsync(req, CancellationToken.None);

    Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    Assert.True(store.IsAuthenticated);
    Assert.Equal("valid-ref", store.RefreshToken);
    Assert.False(expiredEventFired);
  }

  /// <summary>
  /// Resposta 401 em endpoint sem Bearer (ex.: login com senha incorreta) não dispara refresh nem limpa sessão.
  /// </summary>
  [Fact]
  public async Task SendAsync_ignores_401_for_unauthenticated_requests()
  {
    var store = new InMemorySessionStore();
    var refreshCalls = 0;

    using var refresher = new AccountSessionRefresher(store, CreateConfig());
    using var handler = new AuthenticatedHttpMessageHandler(
      store,
      refresher,
      new AsyncStubHandler((req, _) =>
      {
        if (req.RequestUri!.AbsolutePath.EndsWith("/conta/atualizar-token", StringComparison.Ordinal))
        {
          refreshCalls++;
        }

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
      }));

    using var http = new HttpClient(handler);
    using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.liturg.test/conta/entrar")
    {
      Content = new StringContent("""{"email":"a@b.c","password":"wrong"}""", Encoding.UTF8, "application/json")
    };

    using var res = await http.SendAsync(req, CancellationToken.None);

    Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    Assert.Equal(0, refreshCalls);
  }

  private static IConfiguration CreateConfig() =>
    new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = "https://api.liturg.test" })
      .Build();

  private static HttpResponseMessage JsonOk(string json) => new(HttpStatusCode.OK)
  {
    Content = new StringContent(json, Encoding.UTF8, "application/json")
  };

  private sealed class AsyncStubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> onSend)
    : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
      onSend(request, cancellationToken);
  }

  private sealed class InMemorySessionStore : IAccountSessionStore
  {
    public string? Email { get; private set; }
    public string? DisplayName { get; private set; }
    public string? AccessToken { get; private set; }
    public string? RefreshToken { get; private set; }
    public bool IsAuthenticated => !string.IsNullOrEmpty(AccessToken);

    public Task LoadAsync() => Task.CompletedTask;

    public Task SaveSessionAsync(string accessToken, string refreshToken, string email, string displayName)
    {
      AccessToken = accessToken;
      RefreshToken = refreshToken;
      Email = email;
      DisplayName = displayName;
      return Task.CompletedTask;
    }

    public Task ClearAsync()
    {
      AccessToken = null;
      RefreshToken = null;
      Email = null;
      DisplayName = null;
      return Task.CompletedTask;
    }

    public Task UpdateAccessAsync(string accessToken, string refreshToken)
    {
      AccessToken = accessToken;
      RefreshToken = refreshToken;
      return Task.CompletedTask;
    }
  }

  private sealed class StubExternalAuthClient : IExternalAuthProviderClient
  {
    public Task<Result<string>> AcquireIdTokenAsync(string provider, string clientId, CancellationToken cancellationToken) =>
      Task.FromResult(Result.Failure<string>(new Error("account.provider_unavailable", "Indisponível.", ErrorType.ExternalFailure)));
  }

  private sealed class StubFavoritesStore : IFavoritesStore
  {
    public long Version => 0;
    public IReadOnlyList<string> PrayerIds => [];
    public Task LoadAsync() => Task.CompletedTask;
    public bool IsFavorite(string prayerId) => false;
    public Task ToggleAsync(string prayerId) => Task.CompletedTask;
    public Task ApplyRemoteAsync(long version, IReadOnlyList<string> prayerIds) => Task.CompletedTask;
    public Task SetVersionAsync(long version) => Task.CompletedTask;
  }

  private sealed class StubPreferencesStore : IUserPreferencesStore
  {
    public decimal ReadingScale => 1.0m;
    public LiturgAppearance Appearance => LiturgAppearance.Pergaminho;
    public bool HapticsEnabled => false;
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveAsync(decimal readingScale, LiturgAppearance appearance, bool hapticsEnabled) => Task.CompletedTask;
  }

  private sealed class StubRosaryCompletionStore : IRosaryCompletionStore
  {
    public long Version => 0;
    public IReadOnlyList<LocalRosaryCompletion> Entries => [];
    public Task LoadAsync() => Task.CompletedTask;
    public Task AddAsync(LocalRosaryCompletion entry) => Task.CompletedTask;
    public Task MergeRemoteAsync(long version, IReadOnlyList<LocalRosaryCompletion> remoteEntries) => Task.CompletedTask;
  }
}
