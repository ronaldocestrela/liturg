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

  private static AccountSessionService CreateService(
    IAccountSessionStore store,
    Func<HttpRequestMessage, HttpResponseMessage> handler)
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
      new AccountConflictState());
    return new AccountSessionService(store, api, sync);
  }

  private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
    : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
      Task.FromResult(handler(request));
  }

  private sealed class InMemoryAccountSessionStore : IAccountSessionStore
  {
    public string? Email { get; private set; }
    public string? DisplayName { get; private set; }
    public string? AccessToken { get; private set; }
    public bool IsAuthenticated => !string.IsNullOrWhiteSpace(AccessToken);

    public Task LoadAsync() => Task.CompletedTask;

    public Task SaveSessionAsync(string accessToken, string refreshToken, string email, string displayName)
    {
      AccessToken = accessToken;
      Email = email;
      DisplayName = displayName;
      return Task.CompletedTask;
    }

    public Task ClearAsync()
    {
      AccessToken = null;
      Email = null;
      DisplayName = null;
      return Task.CompletedTask;
    }

    public Task UpdateAccessAsync(string accessToken, string refreshToken)
    {
      AccessToken = accessToken;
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
}
