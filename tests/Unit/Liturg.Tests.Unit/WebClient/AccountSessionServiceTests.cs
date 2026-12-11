using System.Net;
using System.Text;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Liturg.SharedKernel;
using Liturg.UI.Razor.Theme;
using Microsoft.Extensions.Configuration;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Testes do serviço de sessão de conta com retorno Result e resiliência offline.
/// </summary>
public sealed class AccountSessionServiceTests
{
  /// <summary>
  /// Entrada válida salva sessão e retorna sucesso.
  /// </summary>
  [Fact]
  public async Task SignInAsync_saves_session_and_returns_success()
  {
    const string json = """{"accessToken":"acc-1","refreshToken":"ref-1","email":"devoto@liturg.test","displayName":"Devoto"}""";
    var store = new InMemoryAccountSessionStore();
    var service = CreateService(
      store,
      req => req.RequestUri!.AbsolutePath.EndsWith("/conta/entrar", StringComparison.Ordinal)
        ? new HttpResponseMessage(HttpStatusCode.OK)
        {
          Content = new StringContent(json, Encoding.UTF8, "application/json")
        }
        : req.RequestUri!.AbsolutePath.EndsWith("/conta/terco/conclusoes", StringComparison.Ordinal)
          ? new HttpResponseMessage(HttpStatusCode.OK)
          {
            Content = new StringContent("""{"version":1,"entries":[]}""", Encoding.UTF8, "application/json")
          }
          : req.RequestUri!.AbsolutePath.EndsWith("/conta/preferencias", StringComparison.Ordinal)
            ? new HttpResponseMessage(HttpStatusCode.OK)
            {
              Content = new StringContent("""{"version":1,"appearance":"pergaminho","readingScale":1.0}""", Encoding.UTF8, "application/json")
            }
            : new HttpResponseMessage(HttpStatusCode.OK)
            {
              Content = new StringContent("""{"version":1,"prayerIds":[]}""", Encoding.UTF8, "application/json")
            });

    var result = await service.SignInAsync("devoto@liturg.test", "Senha123!", CancellationToken.None);

    Assert.True(result.IsSuccess);
    Assert.True(store.IsAuthenticated);
    Assert.Equal("devoto@liturg.test", store.Email);
    Assert.Equal("Devoto", store.DisplayName);
  }

  /// <summary>
  /// Credenciais inválidas retornam Result.Failure sem lançar exceção.
  /// </summary>
  [Fact]
  public async Task SignInAsync_returns_failure_on_unauthorized()
  {
    var store = new InMemoryAccountSessionStore();
    var service = CreateService(store, _ => new HttpResponseMessage(HttpStatusCode.Unauthorized));

    var result = await service.SignInAsync("devoto@liturg.test", "errada", CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal("account.invalid_credentials", result.Error.Code);
    Assert.False(store.IsAuthenticated);
  }

  /// <summary>
  /// Cadastro com e-mail já em uso retorna erro de conflito sem lançar exceção.
  /// </summary>
  [Fact]
  public async Task RegisterAsync_returns_conflict_on_unprocessable_entity()
  {
    var store = new InMemoryAccountSessionStore();
    var service = CreateService(store, _ => new HttpResponseMessage(HttpStatusCode.UnprocessableEntity));

    var result = await service.RegisterAsync("devoto@liturg.test", "Senha123!", "Devoto", CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal("account.email_taken", result.Error.Code);
    Assert.Equal(ErrorType.Conflict, result.Error.ErrorType);
  }

  /// <summary>
  /// Falha de rede / modo offline retorna Result.Failure com código account.offline.
  /// </summary>
  [Fact]
  public async Task SignInAsync_returns_offline_failure_when_network_unavailable()
  {
    var store = new InMemoryAccountSessionStore();
    var service = CreateService(store, _ => throw new HttpRequestException("Sem conexão"));

    var result = await service.SignInAsync("devoto@liturg.test", "Senha123!", CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal("account.offline", result.Error.Code);
    Assert.Equal(ErrorType.ExternalFailure, result.Error.ErrorType);
  }

  /// <summary>
  /// Campos obrigatórios vazios falham na validação antes de chamar a API.
  /// </summary>
  [Fact]
  public async Task SignInAsync_returns_validation_error_when_fields_missing()
  {
    var store = new InMemoryAccountSessionStore();
    var called = false;
    var service = CreateService(store, _ =>
    {
      called = true;
      return new HttpResponseMessage(HttpStatusCode.OK);
    });

    var result = await service.SignInAsync("", "", CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.Validation, result.Error.ErrorType);
    Assert.False(called);
  }

  /// <summary>
  /// Chamadas concorrentes e repetidas a InitializeAsync compartilham a mesma inicialização.
  /// </summary>
  [Fact]
  public async Task InitializeAsync_coalesces_concurrent_and_repeated_calls()
  {
    var loadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var allowLoadToFinish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var store = new CountingAsyncSessionStore(loadStarted, allowLoadToFinish);
    var service = CreateService(store, _ => new HttpResponseMessage(HttpStatusCode.OK));

    var first = service.InitializeAsync();
    await loadStarted.Task;
    var second = service.InitializeAsync();

    allowLoadToFinish.SetResult();
    await Task.WhenAll(first, second);
    await service.InitializeAsync();

    Assert.Equal(1, store.LoadCount);
    Assert.True(service.IsInitialized);
  }

  /// <summary>
  /// Logout limpa a sessão local e notifica ouvintes.
  /// </summary>
  [Fact]
  public async Task SignOutAsync_clears_session_and_raises_changed()
  {
    var store = new InMemoryAccountSessionStore();
    await store.SaveSessionAsync("acc", "ref", "devoto@liturg.test", "Devoto");
    var service = CreateService(store, _ => new HttpResponseMessage(HttpStatusCode.OK));
    var changed = false;
    service.Changed += () => changed = true;

    await service.SignOutAsync();

    Assert.False(store.IsAuthenticated);
    Assert.Null(store.Email);
    Assert.True(changed);
  }

  /// <summary>
  /// Entrada social com Google, Microsoft e Apple obtém id token, autentica na API e salva sessão.
  /// </summary>
  [Theory]
  [InlineData("google", "google-client-id", "maria@liturg.test", "Maria")]
  [InlineData("microsoft", "ms-client-id", "jose@liturg.test", "José")]
  [InlineData("apple", "apple-client-id", "teresa@liturg.test", "Teresa")]
  public async Task SignInWithExternalAsync_saves_session_for_supported_providers(
    string provider,
    string clientId,
    string email,
    string displayName)
  {
    var store = new InMemoryAccountSessionStore();
    var externalAuth = new FakeExternalAuthProviderClient((_, _) =>
      Task.FromResult(Result.Success("fake-id-token")));

    var providersJson =
      $$"""{"providers":[{"provider":"{{provider}}","enabled":true,"clientId":"{{clientId}}"}]}""";
    var sessionJson =
      $$"""{"accessToken":"acc-ext","refreshToken":"ref-ext","expiresInSeconds":900,"email":"{{email}}","displayName":"{{displayName}}"}""";

    var service = CreateService(
      store,
      req =>
      {
        var path = req.RequestUri!.AbsolutePath;
        if (path.EndsWith("/conta/provedores", StringComparison.Ordinal))
        {
          return JsonOk(providersJson);
        }

        if (path.EndsWith($"/conta/entrar/{provider}", StringComparison.Ordinal))
        {
          return JsonOk(sessionJson);
        }

        if (path.EndsWith("/conta/terco/conclusoes", StringComparison.Ordinal))
        {
          return JsonOk("""{"version":1,"entries":[]}""");
        }

        if (path.EndsWith("/conta/preferencias", StringComparison.Ordinal))
        {
          return JsonOk("""{"version":1,"appearance":"pergaminho","readingScale":1.0}""");
        }

        return JsonOk("""{"version":1,"prayerIds":[]}""");
      },
      externalAuth);

    var result = await service.SignInWithExternalAsync(provider, CancellationToken.None);

    Assert.True(result.IsSuccess);
    Assert.True(store.IsAuthenticated);
    Assert.Equal(email, store.Email);
    Assert.Equal(displayName, store.DisplayName);
    Assert.Equal(provider, externalAuth.LastProvider);
    Assert.Equal(clientId, externalAuth.LastClientId);
  }

  /// <summary>
  /// Provedor desabilitado no servidor retorna account.provider_unavailable sem abrir popup externo.
  /// </summary>
  [Fact]
  public async Task SignInWithExternalAsync_returns_provider_unavailable_when_disabled()
  {
    var store = new InMemoryAccountSessionStore();
    var externalCalled = false;
    var externalAuth = new FakeExternalAuthProviderClient((_, _) =>
    {
      externalCalled = true;
      return Task.FromResult(Result.Success("token"));
    });

    var service = CreateService(
      store,
      _ => JsonOk("""{"providers":[{"provider":"google","enabled":false,"clientId":null}]}"""),
      externalAuth);

    var result = await service.SignInWithExternalAsync("google", CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal("account.provider_unavailable", result.Error.Code);
    Assert.False(externalCalled);
    Assert.False(store.IsAuthenticated);
  }

  /// <summary>
  /// Cancelamento pelo usuário retorna account.external_cancelled sem chamar o endpoint de entrada.
  /// </summary>
  [Fact]
  public async Task SignInWithExternalAsync_returns_cancelled_when_user_aborts()
  {
    var store = new InMemoryAccountSessionStore();
    var externalAuth = new FakeExternalAuthProviderClient((_, _) =>
      Task.FromResult(Result.Failure<string>(new Error(
        "account.external_cancelled",
        "Entrada cancelada.",
        ErrorType.Validation))));

    var service = CreateService(
      store,
      _ => JsonOk("""{"providers":[{"provider":"apple","enabled":true,"clientId":"apple-id"}]}"""),
      externalAuth);

    var result = await service.SignInWithExternalAsync("apple", CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal("account.external_cancelled", result.Error.Code);
    Assert.False(store.IsAuthenticated);
  }

  /// <summary>
  /// Ausência de rede ao consultar provedores retorna account.offline.
  /// </summary>
  [Fact]
  public async Task SignInWithExternalAsync_returns_offline_when_network_unavailable()
  {
    var store = new InMemoryAccountSessionStore();
    var service = CreateService(store, _ => throw new HttpRequestException("Sem conexão"));

    var result = await service.SignInWithExternalAsync("microsoft", CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal("account.offline", result.Error.Code);
  }

  /// <summary>
  /// Token rejeitado pelo servidor retorna account.provider_token_invalid.
  /// </summary>
  [Fact]
  public async Task SignInWithExternalAsync_returns_token_invalid_when_api_rejects()
  {
    var store = new InMemoryAccountSessionStore();
    var externalAuth = new FakeExternalAuthProviderClient((_, _) =>
      Task.FromResult(Result.Success("invalid-jwt")));

    var service = CreateService(
      store,
      req => req.RequestUri!.AbsolutePath.EndsWith("/conta/provedores", StringComparison.Ordinal)
        ? JsonOk("""{"providers":[{"provider":"google","enabled":true,"clientId":"g-id"}]}""")
        : new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
          Content = new StringContent(
            """{"title":"Não foi possível validar a entrada social.","code":"account.provider_token_invalid","errorType":"Validation"}""",
            Encoding.UTF8,
            "application/problem+json")
        },
      externalAuth);

    var result = await service.SignInWithExternalAsync("google", CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal("account.provider_token_invalid", result.Error.Code);
  }

  /// <summary>
  /// Retorna apenas provedores habilitados e com ClientId preenchido.
  /// </summary>
  [Fact]
  public async Task GetEnabledExternalProvidersAsync_returns_only_enabled_providers_with_client_id()
  {
    var store = new InMemoryAccountSessionStore();
    var service = CreateService(
      store,
      _ => JsonOk("""
        {
          "providers": [
            {"provider":"google","enabled":true,"clientId":"google-client-id"},
            {"provider":"microsoft","enabled":false,"clientId":null},
            {"provider":"apple","enabled":true,"clientId":""}
          ]
        }
        """));

    var result = await service.GetEnabledExternalProvidersAsync(CancellationToken.None);

    Assert.True(result.IsSuccess);
    Assert.Equal(["google"], result.Value);
  }

  /// <summary>
  /// Quando todos os provedores estão desabilitados, retorna lista vazia com sucesso.
  /// </summary>
  [Fact]
  public async Task GetEnabledExternalProvidersAsync_returns_empty_when_all_disabled()
  {
    var store = new InMemoryAccountSessionStore();
    var service = CreateService(
      store,
      _ => JsonOk("""
        {
          "providers": [
            {"provider":"google","enabled":false,"clientId":null},
            {"provider":"microsoft","enabled":false,"clientId":null},
            {"provider":"apple","enabled":false,"clientId":null}
          ]
        }
        """));

    var result = await service.GetEnabledExternalProvidersAsync(CancellationToken.None);

    Assert.True(result.IsSuccess);
    Assert.Empty(result.Value);
  }

  /// <summary>
  /// Reutiliza o cache em memória após consulta bem-sucedida para evitar chamadas repetidas.
  /// </summary>
  [Fact]
  public async Task GetEnabledExternalProvidersAsync_caches_successful_result()
  {
    var store = new InMemoryAccountSessionStore();
    var calls = 0;
    var service = CreateService(
      store,
      _ =>
      {
        calls++;
        return JsonOk("""{"providers":[{"provider":"google","enabled":true,"clientId":"g-id"}]}""");
      });

    var first = await service.GetEnabledExternalProvidersAsync(CancellationToken.None);
    var second = await service.GetEnabledExternalProvidersAsync(CancellationToken.None);

    Assert.True(first.IsSuccess);
    Assert.True(second.IsSuccess);
    Assert.Equal(["google"], second.Value);
    Assert.Equal(1, calls);
  }

  /// <summary>
  /// Falha de rede retorna account.offline sem cachear o erro, permitindo nova tentativa quando voltar online.
  /// </summary>
  [Fact]
  public async Task GetEnabledExternalProvidersAsync_does_not_cache_offline_failure()
  {
    var store = new InMemoryAccountSessionStore();
    var attempt = 0;
    var service = CreateService(
      store,
      _ =>
      {
        attempt++;
        if (attempt == 1)
        {
          throw new HttpRequestException("Sem conexão");
        }

        return JsonOk("""{"providers":[{"provider":"apple","enabled":true,"clientId":"apple-id"}]}""");
      });

    var first = await service.GetEnabledExternalProvidersAsync(CancellationToken.None);
    var second = await service.GetEnabledExternalProvidersAsync(CancellationToken.None);

    Assert.True(first.IsFailure);
    Assert.Equal("account.offline", first.Error.Code);
    Assert.True(second.IsSuccess);
    Assert.Equal(["apple"], second.Value);
    Assert.Equal(2, attempt);
  }

  private static HttpResponseMessage JsonOk(string json) => new(HttpStatusCode.OK)
  {
    Content = new StringContent(json, Encoding.UTF8, "application/json")
  };

  private static AccountSessionService CreateService(
    IAccountSessionStore store,
    Func<HttpRequestMessage, HttpResponseMessage> handler,
    IExternalAuthProviderClient? externalAuth = null)
  {
    var http = new HttpClient(new StubHttpMessageHandler(handler));
    var config = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = "https://api.liturg.test" })
      .Build();
    var api = new AccountApiClient(http, config, store);
    var sync = new AccountSyncService(
      store,
      api,
      new InMemoryFavoritesStore(),
      new InMemoryPreferencesStore(),
      new InMemoryRosaryCompletionStore());
    return new AccountSessionService(
      store,
      api,
      sync,
      externalAuth ?? new FakeExternalAuthProviderClient((_, _) =>
        Task.FromResult(Result.Failure<string>(new Error("account.provider_unavailable", "Indisponível.", ErrorType.ExternalFailure)))));
  }

  private sealed class FakeExternalAuthProviderClient(
    Func<string, string, Task<Result<string>>> onAcquire) : IExternalAuthProviderClient
  {
    public string? LastProvider { get; private set; }
    public string? LastClientId { get; private set; }

    public Task<Result<string>> AcquireIdTokenAsync(
      string provider,
      string clientId,
      CancellationToken cancellationToken)
    {
      LastProvider = provider;
      LastClientId = clientId;
      return onAcquire(provider, clientId);
    }
  }

  private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
    : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
      Task.FromResult(handler(request));
  }

  private sealed class CountingAsyncSessionStore(
    TaskCompletionSource loadStarted,
    TaskCompletionSource allowFinish) : IAccountSessionStore
  {
    public int LoadCount { get; private set; }
    public string? AccessToken => null;
    public string? RefreshToken => null;
    public string? Email => null;
    public string? DisplayName => null;
    public bool IsAuthenticated => false;

    public async Task LoadAsync()
    {
      LoadCount++;
      loadStarted.TrySetResult();
      await allowFinish.Task;
    }

    public Task SaveSessionAsync(string accessToken, string refreshToken, string email, string displayName) =>
      Task.CompletedTask;

    public Task ClearAsync() => Task.CompletedTask;

    public Task UpdateAccessAsync(string accessToken, string refreshToken) => Task.CompletedTask;
  }

  private sealed class InMemoryAccountSessionStore : IAccountSessionStore
  {
    public string? Email { get; private set; }
    public string? DisplayName { get; private set; }
    public string? AccessToken { get; private set; }
    public string? RefreshToken { get; private set; }
    public bool IsAuthenticated => !string.IsNullOrWhiteSpace(AccessToken);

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

  private sealed class InMemoryFavoritesStore : IFavoritesStore
  {
    public long Version { get; private set; }
    public IReadOnlyList<string> PrayerIds { get; private set; } = [];
    public Task LoadAsync() => Task.CompletedTask;
    public bool IsFavorite(string prayerId) => PrayerIds.Contains(prayerId);
    public Task ToggleAsync(string prayerId) => Task.CompletedTask;
    public Task ApplyRemoteAsync(long version, IReadOnlyList<string> prayerIds)
    {
      Version = version;
      PrayerIds = prayerIds;
      return Task.CompletedTask;
    }

    public Task SetVersionAsync(long version)
    {
      Version = version;
      return Task.CompletedTask;
    }
  }

  private sealed class InMemoryPreferencesStore : IUserPreferencesStore
  {
    public decimal ReadingScale => 1.0m;
    public LiturgAppearance Appearance => LiturgAppearance.Pergaminho;
    public bool HapticsEnabled => false;
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveAsync(decimal readingScale, LiturgAppearance appearance, bool hapticsEnabled) => Task.CompletedTask;
  }

  private sealed class InMemoryRosaryCompletionStore : IRosaryCompletionStore
  {
    private readonly List<LocalRosaryCompletion> _entries = [];
    public long Version { get; private set; }
    public IReadOnlyList<LocalRosaryCompletion> Entries => _entries;
    public Task LoadAsync() => Task.CompletedTask;

    public Task AddAsync(LocalRosaryCompletion entry)
    {
      if (_entries.All(e => e.Id != entry.Id))
      {
        _entries.Add(entry);
      }

      return Task.CompletedTask;
    }

    public Task MergeRemoteAsync(long version, IReadOnlyList<LocalRosaryCompletion> remoteEntries)
    {
      Version = Math.Max(Version, version);
      foreach (var entry in remoteEntries)
      {
        if (_entries.All(e => e.Id != entry.Id))
        {
          _entries.Add(entry);
        }
      }

      return Task.CompletedTask;
    }
  }
}
