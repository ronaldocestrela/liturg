using System.Net;
using System.Text;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Liturg.SharedKernel;
using Liturg.UI.Razor.Theme;
using Microsoft.Extensions.Configuration;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Testes de sincronização automática para os dados mais recentes em <see cref="AccountSyncService"/>.
/// </summary>
public sealed class AccountSyncServiceTests
{
  /// <summary>
  /// Ao sincronizar na sessão, aplica automaticamente os favoritos mais recentes do servidor
  /// quando a versão remota é superior à versão local.
  /// </summary>
  [Fact]
  public async Task SyncLatestOnSessionAsync_aplica_favoritos_mais_recentes_do_servidor()
  {
    var favorites = new FakeFavoritesStore(version: 0, prayerIds: ["ave-maria"]);
    var preferences = new FakePreferencesStore(1.0m, LiturgAppearance.Pergaminho, hapticsEnabled: true);
    var completions = new FakeCompletionStore();
    var putFavoritesCalled = false;

    var sync = CreateSync(
      favorites,
      preferences,
      completions,
      req =>
      {
        var path = req.RequestUri!.AbsolutePath;
        if (path.EndsWith("/conta/favoritos", StringComparison.Ordinal))
        {
          if (req.Method == HttpMethod.Put)
          {
            putFavoritesCalled = true;
          }

          return JsonOk("""{"version":4,"prayerIds":["salve-rainha","credo"]}""");
        }

        if (path.EndsWith("/conta/preferencias", StringComparison.Ordinal))
        {
          return JsonOk("""{"version":2,"appearance":"vigilia","readingScale":1.15}""");
        }

        return JsonOk("""{"version":1,"entries":[]}""");
      });

    var result = await sync.SyncLatestOnSessionAsync(CancellationToken.None);

    Assert.True(result.IsSuccess);
    Assert.False(putFavoritesCalled);
    Assert.Equal(4, favorites.Version);
    Assert.Equal(["salve-rainha", "credo"], favorites.PrayerIds);
    Assert.Equal(LiturgAppearance.Vigilia, preferences.Appearance);
    Assert.Equal(1.15m, preferences.ReadingScale);
    Assert.True(preferences.HapticsEnabled);
  }

  /// <summary>
  /// Em conta nova (versão 0 no servidor), preserva os favoritos locais salvos offline e os envia para a conta.
  /// </summary>
  [Fact]
  public async Task SyncLatestOnSessionAsync_envia_favoritos_locais_quando_conta_esta_na_versao_zero()
  {
    var favorites = new FakeFavoritesStore(version: 0, prayerIds: ["pai-nosso", "ave-maria"]);
    var preferences = new FakePreferencesStore(1.15m, LiturgAppearance.Vigilia, hapticsEnabled: false);
    var completions = new FakeCompletionStore();
    var putFavoritesCalls = 0;
    var putPreferencesCalls = 0;

    var sync = CreateSync(
      favorites,
      preferences,
      completions,
      req =>
      {
        var path = req.RequestUri!.AbsolutePath;
        if (path.EndsWith("/conta/favoritos", StringComparison.Ordinal))
        {
          if (req.Method == HttpMethod.Get)
          {
            return JsonOk("""{"version":0,"prayerIds":[]}""");
          }

          putFavoritesCalls++;
          return JsonOk("""{"version":1,"prayerIds":["pai-nosso","ave-maria"]}""");
        }

        if (path.EndsWith("/conta/preferencias", StringComparison.Ordinal))
        {
          if (req.Method == HttpMethod.Get)
          {
            return JsonOk("""{"version":0,"appearance":"pergaminho","readingScale":1.0}""");
          }

          putPreferencesCalls++;
          return JsonOk("""{"version":1,"appearance":"vigilia","readingScale":1.15}""");
        }

        return JsonOk("""{"version":1,"entries":[]}""");
      });

    var result = await sync.SyncLatestOnSessionAsync(CancellationToken.None);

    Assert.True(result.IsSuccess);
    Assert.Equal(1, putFavoritesCalls);
    Assert.Equal(1, putPreferencesCalls);
    Assert.Equal(1, favorites.Version);
    Assert.Equal(["pai-nosso", "ave-maria"], favorites.PrayerIds);
  }

  /// <summary>
  /// Quando o envio de favoritos recebe conflito de versão (422), busca e aplica automaticamente
  /// a cópia mais recente do servidor sem exigir escolha manual.
  /// </summary>
  [Fact]
  public async Task TrySyncFavoritesAsync_em_conflito_422_atualiza_para_dados_mais_recentes_do_servidor()
  {
    var favorites = new FakeFavoritesStore(version: 1, prayerIds: ["ave-maria"]);
    var preferences = new FakePreferencesStore(1.0m, LiturgAppearance.Pergaminho, hapticsEnabled: true);
    var completions = new FakeCompletionStore();
    var getFavoritesCalls = 0;

    var sync = CreateSync(
      favorites,
      preferences,
      completions,
      req =>
      {
        if (req.Method == HttpMethod.Put && req.RequestUri!.AbsolutePath.EndsWith("/conta/favoritos", StringComparison.Ordinal))
        {
          return new HttpResponseMessage(HttpStatusCode.UnprocessableEntity);
        }

        getFavoritesCalls++;
        return JsonOk("""{"version":5,"prayerIds":["magnificat","salve-rainha"]}""");
      });

    var result = await sync.TrySyncFavoritesAsync(CancellationToken.None);

    Assert.True(result.IsSuccess);
    Assert.Equal(1, getFavoritesCalls);
    Assert.Equal(5, favorites.Version);
    Assert.Equal(["magnificat", "salve-rainha"], favorites.PrayerIds);
  }

  /// <summary>
  /// Quando o envio de preferências recebe conflito de versão (422), aplica automaticamente
  /// tema e escala mais recentes do servidor preservando a háptica local.
  /// </summary>
  [Fact]
  public async Task TrySyncPreferencesAsync_em_conflito_422_atualiza_para_preferencias_mais_recentes_do_servidor()
  {
    var favorites = new FakeFavoritesStore(version: 0, prayerIds: []);
    var preferences = new FakePreferencesStore(1.0m, LiturgAppearance.Pergaminho, hapticsEnabled: true);
    var completions = new FakeCompletionStore();

    var sync = CreateSync(
      favorites,
      preferences,
      completions,
      req =>
      {
        if (req.Method == HttpMethod.Put && req.RequestUri!.AbsolutePath.EndsWith("/conta/preferencias", StringComparison.Ordinal))
        {
          return new HttpResponseMessage(HttpStatusCode.UnprocessableEntity);
        }

        return JsonOk("""{"version":3,"appearance":"sistema","readingScale":1.3}""");
      });

    var result = await sync.TrySyncPreferencesAsync(CancellationToken.None);

    Assert.True(result.IsSuccess);
    Assert.Equal(LiturgAppearance.Sistema, preferences.Appearance);
    Assert.Equal(1.3m, preferences.ReadingScale);
    Assert.True(preferences.HapticsEnabled);
  }

  /// <summary>
  /// Falha de rede durante a sincronização retorna Result.Failure sem lançar exceção e preserva dados locais.
  /// </summary>
  [Fact]
  public async Task SyncLatestOnSessionAsync_sem_rede_retorna_falha_e_preserva_dados_locais()
  {
    var favorites = new FakeFavoritesStore(version: 2, prayerIds: ["ave-maria"]);
    var preferences = new FakePreferencesStore(1.15m, LiturgAppearance.Vigilia, hapticsEnabled: true);
    var completions = new FakeCompletionStore();

    var sync = CreateSync(
      favorites,
      preferences,
      completions,
      _ => throw new HttpRequestException("Sem conexão"));

    var result = await sync.SyncLatestOnSessionAsync(CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.ExternalFailure, result.Error.ErrorType);
    Assert.Equal(2, favorites.Version);
    Assert.Equal(["ave-maria"], favorites.PrayerIds);
    Assert.Equal(LiturgAppearance.Vigilia, preferences.Appearance);
  }

  private static AccountSyncService CreateSync(
    IFavoritesStore favorites,
    IUserPreferencesStore preferences,
    IRosaryCompletionStore completions,
    Func<HttpRequestMessage, HttpResponseMessage> handler)
  {
    var session = new FakeSessionStore();
    var config = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = "https://api.liturg.test" })
      .Build();
    var api = new AccountApiClient(new HttpClient(new StubHandler(handler)), config, session);
    return new AccountSyncService(session, api, favorites, preferences, completions);
  }

  private static HttpResponseMessage JsonOk(string json) => new(HttpStatusCode.OK)
  {
    Content = new StringContent(json, Encoding.UTF8, "application/json")
  };

  private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
      Task.FromResult(handler(request));
  }

  private sealed class FakeSessionStore : IAccountSessionStore
  {
    public string? Email => "devoto@liturg.test";
    public string? DisplayName => "Devoto";
    public string? AccessToken => "token-jwt";
    public string? RefreshToken => null;
    public bool IsAuthenticated => true;
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveSessionAsync(string accessToken, string refreshToken, string email, string displayName) => Task.CompletedTask;
    public Task ClearAsync() => Task.CompletedTask;
    public Task UpdateAccessAsync(string accessToken, string refreshToken) => Task.CompletedTask;
  }

  private sealed class FakeFavoritesStore(long version, IReadOnlyList<string> prayerIds) : IFavoritesStore
  {
    public long Version { get; private set; } = version;
    public IReadOnlyList<string> PrayerIds { get; private set; } = prayerIds;
    public Task LoadAsync() => Task.CompletedTask;
    public bool IsFavorite(string prayerId) => PrayerIds.Contains(prayerId);
    public Task ToggleAsync(string prayerId) => Task.CompletedTask;

    public Task ApplyRemoteAsync(long newVersion, IReadOnlyList<string> newPrayerIds)
    {
      Version = newVersion;
      PrayerIds = newPrayerIds;
      return Task.CompletedTask;
    }

    public Task SetVersionAsync(long newVersion)
    {
      Version = newVersion;
      return Task.CompletedTask;
    }
  }

  private sealed class FakePreferencesStore(
    decimal readingScale,
    LiturgAppearance appearance,
    bool hapticsEnabled) : IUserPreferencesStore
  {
    public decimal ReadingScale { get; private set; } = readingScale;
    public LiturgAppearance Appearance { get; private set; } = appearance;
    public bool HapticsEnabled { get; private set; } = hapticsEnabled;
    public Task LoadAsync() => Task.CompletedTask;

    public Task SaveAsync(decimal scale, LiturgAppearance newAppearance, bool newHapticsEnabled)
    {
      ReadingScale = scale;
      Appearance = newAppearance;
      HapticsEnabled = newHapticsEnabled;
      return Task.CompletedTask;
    }
  }

  private sealed class FakeCompletionStore : IRosaryCompletionStore
  {
    private readonly List<LocalRosaryCompletion> _entries = [];
    public long Version { get; private set; }
    public IReadOnlyList<LocalRosaryCompletion> Entries => _entries;
    public Task LoadAsync() => Task.CompletedTask;
    public Task AddAsync(LocalRosaryCompletion entry) => Task.CompletedTask;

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
