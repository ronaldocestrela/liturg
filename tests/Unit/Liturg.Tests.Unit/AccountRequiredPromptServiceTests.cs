using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Liturg.Modules.Rosary.Domain;
using Liturg.SharedKernel;
using Liturg.UI.Razor.Models;
using Liturg.UI.Razor.Theme;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Liturg.Tests.Unit;

/// <summary>
/// Testes unitários para <see cref="AccountRequiredPromptService"/>, <see cref="PendingAccountAction"/> e <see cref="AccountTabNavigation"/>.
/// </summary>
public sealed class AccountRequiredPromptServiceTests
{
  private sealed class FixedClock(DateOnly today) : IClock
  {
    public DateOnly Today { get; } = today;
  }

  private sealed class FakeActivityStore : IDevotionalActivityStore
  {
    private readonly List<LocalDevotionalActivity> _entries = [];

    public IReadOnlyList<LocalDevotionalActivity> Entries => _entries;

    public long Version => _entries.Count;

    public Task LoadAsync() => Task.CompletedTask;

    public Task AddAsync(LocalDevotionalActivity entry)
    {
      _entries.Add(entry);
      return Task.CompletedTask;
    }

    public Task MergeRemoteAsync(long version, IReadOnlyList<LocalDevotionalActivity> remoteEntries)
    {
      _entries.Clear();
      _entries.AddRange(remoteEntries);
      return Task.CompletedTask;
    }
  }

  private sealed class FakeFavoritesStore : IFavoritesStore
  {
    private readonly List<string> _ids = [];

    public IReadOnlyList<string> PrayerIds => _ids;

    public long Version { get; private set; }

    public Task LoadAsync() => Task.CompletedTask;

    public bool IsFavorite(string prayerId) =>
      _ids.Any(id => string.Equals(id, prayerId, StringComparison.OrdinalIgnoreCase));

    public Task ToggleAsync(string prayerId)
    {
      var existing = _ids.FindIndex(id => string.Equals(id, prayerId, StringComparison.OrdinalIgnoreCase));
      if (existing >= 0)
      {
        _ids.RemoveAt(existing);
      }
      else
      {
        _ids.Add(prayerId);
      }

      return Task.CompletedTask;
    }

    public Task ApplyRemoteAsync(long version, IReadOnlyList<string> prayerIds)
    {
      Version = version;
      _ids.Clear();
      _ids.AddRange(prayerIds);
      return Task.CompletedTask;
    }

    public Task SetVersionAsync(long version)
    {
      Version = version;
      return Task.CompletedTask;
    }
  }

  private sealed class FakeRosaryCompletionStore : IRosaryCompletionStore
  {
    private readonly List<LocalRosaryCompletion> _entries = [];

    public IReadOnlyList<LocalRosaryCompletion> Entries => _entries;

    public long Version => _entries.Count;

    public Task LoadAsync() => Task.CompletedTask;

    public Task AddAsync(LocalRosaryCompletion entry)
    {
      _entries.Add(entry);
      return Task.CompletedTask;
    }

    public Task MergeRemoteAsync(long version, IReadOnlyList<LocalRosaryCompletion> remoteEntries)
    {
      _entries.Clear();
      _entries.AddRange(remoteEntries);
      return Task.CompletedTask;
    }
  }

  private sealed class FakeAchievementCelebrationStore : IAchievementCelebrationStore
  {
    private readonly HashSet<string> _ids = [];

    public IReadOnlySet<string> CelebratedIds => _ids;

    public Task LoadAsync() => Task.CompletedTask;

    public Task MarkCelebratedAsync(IEnumerable<string> achievementIds)
    {
      foreach (var id in achievementIds)
      {
        _ids.Add(id);
      }

      return Task.CompletedTask;
    }
  }

  private sealed class FakeSessionStore : IAccountSessionStore
  {
    public string? Email => null;

    public string? DisplayName => null;

    public string? AccessToken => null;

    public string? RefreshToken => null;

    public bool IsAuthenticated => false;

    public Task LoadAsync() => Task.CompletedTask;

    public Task SaveSessionAsync(string accessToken, string refreshToken, string email, string displayName) =>
      Task.CompletedTask;

    public Task ClearAsync() => Task.CompletedTask;

    public Task UpdateAccessAsync(string accessToken, string refreshToken) => Task.CompletedTask;
  }

  private sealed class FakePreferencesStore : IUserPreferencesStore
  {
    public decimal ReadingScale => 1m;

    public LiturgAppearance Appearance => default;

    public bool HapticsEnabled => true;

    public Task LoadAsync() => Task.CompletedTask;

    public Task SaveAsync(decimal scale, LiturgAppearance appearance, bool hapticsEnabled) =>
      Task.CompletedTask;
  }

  private sealed class FakeRosaryProgressStore : IRosaryProgressStore
  {
    public Task<RosaryProgress> LoadAsync(RosaryKind kind, MysterySetId mysterySet) =>
      Task.FromResult(RosaryProgress.Start(kind, mysterySet));

    public Task SaveAsync(RosaryProgress progress) => Task.CompletedTask;

    public Task ClearAsync(RosaryKind kind) => Task.CompletedTask;
  }

  private sealed class StubHttpMessageHandler : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
      Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK));
  }

  private static (
    AccountRequiredPromptService Service,
    FakeActivityStore Activities,
    FakeFavoritesStore Favorites,
    FakeRosaryCompletionStore Completions,
    ShareFeedbackService ShareFeedback,
    Func<DateTimeOffset> GetNow,
    Action<DateTimeOffset> SetNow) CreateSut()
  {
    var now = new DateTimeOffset(2026, 12, 30, 18, 0, 0, TimeSpan.Zero);
    var clock = new FixedClock(new DateOnly(2026, 12, 30));
    var pendingStore = new InMemoryPendingAccountActionStore();
    var activities = new FakeActivityStore();
    var favorites = new FakeFavoritesStore();
    var completions = new FakeRosaryCompletionStore();
    var sessionStore = new FakeSessionStore();
    var config = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = "http://localhost:5001" })
      .Build();
    var api = new AccountApiClient(
      new HttpClient(new StubHttpMessageHandler()) { BaseAddress = new Uri("http://localhost/") },
      config,
      sessionStore);
    var sync = new AccountSyncService(
      sessionStore,
      api,
      favorites,
      new FakePreferencesStore(),
      completions,
      activities);
    var celebration = new AchievementCelebrationService(
      completions,
      favorites,
      new FakeAchievementCelebrationStore(),
      clock);
    var shareFeedback = new ShareFeedbackService(TimeSpan.Zero);

    var sut = new AccountRequiredPromptService(
      pendingStore,
      activities,
      favorites,
      completions,
      sync,
      celebration,
      shareFeedback,
      clock,
      () => now);

    return (sut, activities, favorites, completions, shareFeedback, () => now, v => now = v);
  }

  /// <summary>
  /// Verifica parsing de modo inicial e geração de rota de autenticação em AccountTabNavigation.
  /// </summary>
  [Fact]
  public void AccountTabNavigation_resolve_modo_cadastro_e_entrar()
  {
    Assert.True(AccountTabNavigation.ParsePreferRegisterFromUri("https://liturg.app/conta?modo=cadastro"));
    Assert.False(AccountTabNavigation.ParsePreferRegisterFromUri("https://liturg.app/conta?modo=entrar"));
    Assert.False(AccountTabNavigation.ParsePreferRegisterFromUri("https://liturg.app/conta"));
    Assert.Equal("/conta?modo=cadastro", AccountTabNavigation.ToAuthRoute(registerMode: true));
    Assert.Equal("/conta?modo=entrar", AccountTabNavigation.ToAuthRoute(registerMode: false));
  }

  /// <summary>
  /// Ao concluir autenticação com ação pendente de liturgia, registra atividade, mostra toast e retorna rota original.
  /// </summary>
  [Fact]
  public async Task CompletePendingAfterAuthAsync_conclui_liturgia_e_exibe_toast()
  {
    var (sut, activities, _, _, shareFeedback, getNow, _) = CreateSut();
    var date = new DateOnly(2026, 12, 30);

    sut.Open(PendingAccountAction.ForLiturgyCompletion(date, "Sexto dia da Oitava do Natal", "/liturgia", getNow()));
    Assert.True(sut.IsOpen);

    var authRoute = await sut.CommitPendingAndBuildRouteAsync(registerMode: true);
    Assert.Equal("/conta?modo=cadastro", authRoute);
    Assert.False(sut.IsOpen);
    Assert.NotNull(sut.GetActivePendingNotice());

    var returnPath = await sut.CompletePendingAfterAuthAsync(CancellationToken.None);

    Assert.Equal("/liturgia", returnPath);
    Assert.True(((IDevotionalActivityStore)activities).HasLiturgyCompleted(date));
    Assert.Equal("Leitura da liturgia marcada como concluída.", shareFeedback.Message);
    Assert.Null(sut.ActivePendingAction);
  }

  /// <summary>
  /// A ação pendente de favoritar oração é idempotente e não desfavorita caso a oração já esteja favoritada na conta.
  /// </summary>
  [Fact]
  public async Task CompletePendingAfterAuthAsync_favorito_e_idempotente()
  {
    var (sut, _, favorites, _, shareFeedback, getNow, _) = CreateSut();
    await favorites.ToggleAsync("pai-nosso");
    Assert.True(favorites.IsFavorite("pai-nosso"));

    sut.Open(PendingAccountAction.ForPrayerFavorite("pai-nosso", "Pai Nosso", "/oracoes/pai-nosso", getNow()));
    await sut.CommitPendingAndBuildRouteAsync(registerMode: false);

    var returnPath = await sut.CompletePendingAfterAuthAsync(CancellationToken.None);

    Assert.Equal("/oracoes/pai-nosso", returnPath);
    Assert.True(favorites.IsFavorite("pai-nosso"));
    Assert.Equal("Oração adicionada aos favoritos.", shareFeedback.Message);
  }

  /// <summary>
  /// Ação pendente é descartada ao sair de /conta sem autenticar, mas preservada durante login social.
  /// </summary>
  [Fact]
  public async Task DiscardPendingIfNotOnAccountAsync_descarta_ao_sair_e_preserva_em_login_social()
  {
    var (sut, _, _, _, _, getNow, _) = CreateSut();

    sut.Open(PendingAccountAction.ForPrayerCompletion("ave-maria", "Ave Maria", new DateOnly(2026, 12, 30), "/oracoes/ave-maria", getNow()));
    await sut.CommitPendingAndBuildRouteAsync(registerMode: true);

    await sut.DiscardPendingIfNotOnAccountAsync("https://liturg.app/conta?modo=cadastro");
    Assert.NotNull(sut.ActivePendingAction);

    sut.SetExternalAuthInProgress(true);
    await sut.DiscardPendingIfNotOnAccountAsync("https://liturg.app/oracoes");
    Assert.NotNull(sut.ActivePendingAction);

    sut.SetExternalAuthInProgress(false);
    await sut.DiscardPendingIfNotOnAccountAsync("https://liturg.app/oracoes");
    Assert.Null(sut.ActivePendingAction);
  }

  /// <summary>
  /// Ação pendente expirada após 15 minutos é descartada e não é executada após login.
  /// </summary>
  [Fact]
  public async Task CompletePendingAfterAuthAsync_ignora_acao_expirada()
  {
    var (sut, _, _, completions, shareFeedback, getNow, setNow) = CreateSut();

    sut.Open(PendingAccountAction.ForRosaryCompletion("SANTO_TERCO", "GLORIOSOS", "Santo Terço", "/tercos/SANTO_TERCO", getNow()));
    await sut.CommitPendingAndBuildRouteAsync(registerMode: true);

    setNow(getNow().AddMinutes(16));
    Assert.Null(sut.GetActivePendingNotice());

    var returnPath = await sut.CompletePendingAfterAuthAsync(CancellationToken.None);
    Assert.Null(returnPath);
    Assert.Empty(completions.Entries);
    Assert.Null(shareFeedback.Message);
  }
}
