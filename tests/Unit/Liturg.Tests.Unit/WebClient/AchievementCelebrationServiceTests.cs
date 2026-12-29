using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Liturg.SharedKernel;
using Liturg.Web.Client.Services;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Testes unitários para detecção, enfileiramento e persistência da celebração de conquistas.
/// </summary>
public sealed class AchievementCelebrationServiceTests
{
  /// <summary>
  /// Concluir o primeiro terço enfileira a conquista Primeiro Terço e dispara o evento Changed.
  /// </summary>
  [Fact]
  public async Task Enfileira_conquista_ao_concluir_primeiro_terco()
  {
    var completions = new InMemoryRosaryCompletionStore();
    var favorites = new InMemoryFavoritesStore();
    var celebrated = new InMemoryAchievementCelebrationStore();
    var clock = new FixedClock(new DateOnly(2026, 12, 7));
    var service = new AchievementCelebrationService(completions, favorites, celebrated, clock);

    var changedCount = 0;
    service.Changed += () => changedCount++;

    var before = await service.CaptureUnlockedSnapshotAsync();
    await completions.AddAsync(new LocalRosaryCompletion(
      Guid.NewGuid(),
      "SANTO_TERCO",
      "GOZOSOS",
      new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero)));

    await service.CheckForNewAchievementsAsync(before);

    Assert.NotNull(service.Current);
    Assert.Equal("primeiro-terco", service.Current!.Id);
    Assert.Equal("Primeiro Terço", service.Current.Title);
    Assert.Equal(1, service.CurrentIndex);
    Assert.Equal(1, service.TotalInBatch);
    Assert.Equal(1, changedCount);
    Assert.Contains("primeiro-terco", celebrated.CelebratedIds);
  }

  /// <summary>
  /// Quando uma ação desbloqueia múltiplas conquistas simultaneamente, exibe-as em fila FIFO.
  /// </summary>
  [Fact]
  public async Task Enfileira_multiplas_conquistas_simultaneas_e_avanca_ao_dispensar()
  {
    var completions = new InMemoryRosaryCompletionStore();
    var favorites = new InMemoryFavoritesStore();
    var celebrated = new InMemoryAchievementCelebrationStore();
    var clock = new FixedClock(new DateOnly(2026, 12, 7));

    var baseInstant = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    // 6 terços já concluídos (3 mistérios diferentes + 1 outra devoção)
    await completions.AddAsync(new LocalRosaryCompletion(Guid.NewGuid(), "SANTO_TERCO", "GOZOSOS", baseInstant));
    await completions.AddAsync(new LocalRosaryCompletion(Guid.NewGuid(), "SANTO_TERCO", "DOLOROSOS", baseInstant.AddDays(1)));
    await completions.AddAsync(new LocalRosaryCompletion(Guid.NewGuid(), "SANTO_TERCO", "GLORIOSOS", baseInstant.AddDays(2)));
    await completions.AddAsync(new LocalRosaryCompletion(Guid.NewGuid(), "SANTO_TERCO", "GOZOSOS", baseInstant.AddDays(3)));
    await completions.AddAsync(new LocalRosaryCompletion(Guid.NewGuid(), "SANTO_TERCO", "DOLOROSOS", baseInstant.AddDays(4)));
    await completions.AddAsync(new LocalRosaryCompletion(Guid.NewGuid(), "DIVINA_MISERICORDIA", "GOZOSOS", baseInstant.AddDays(5)));

    var service = new AchievementCelebrationService(completions, favorites, celebrated, clock);
    var before = await service.CaptureUnlockedSnapshotAsync();

    // 7º terço com o 4º conjunto de mistérios (Luminosos) desbloqueia Constância no Terço e Ciclo dos Mistérios juntos.
    await completions.AddAsync(new LocalRosaryCompletion(Guid.NewGuid(), "SANTO_TERCO", "LUMINOSOS", baseInstant.AddDays(6)));
    await service.CheckForNewAchievementsAsync(before);

    Assert.Equal(2, service.TotalInBatch);
    Assert.Equal(1, service.CurrentIndex);
    Assert.Equal("constancia-terco", service.Current?.Id);

    service.DismissCurrent();

    Assert.Equal(2, service.TotalInBatch);
    Assert.Equal(2, service.CurrentIndex);
    Assert.Equal("ciclo-misterios", service.Current?.Id);

    service.DismissCurrent();

    Assert.Null(service.Current);
    Assert.Equal(0, service.CurrentIndex);
    Assert.Equal(0, service.TotalInBatch);
  }

  /// <summary>
  /// Desfavoritar e favoritar novamente a 3ª oração não repete o modal de Tesouro de Orações.
  /// </summary>
  [Fact]
  public async Task Nao_repete_conquista_ja_celebrada_ao_desfavoritar_e_refavoritar()
  {
    var completions = new InMemoryRosaryCompletionStore();
    var favorites = new InMemoryFavoritesStore();
    var celebrated = new InMemoryAchievementCelebrationStore();
    var clock = new FixedClock(new DateOnly(2026, 12, 7));
    var service = new AchievementCelebrationService(completions, favorites, celebrated, clock);

    await favorites.ToggleAsync("ave-maria");
    await favorites.ToggleAsync("pai-nosso");

    var beforeThird = await service.CaptureUnlockedSnapshotAsync();
    await favorites.ToggleAsync("salve-rainha");
    await service.CheckForNewAchievementsAsync(beforeThird);

    Assert.Equal("tesouro-oracoes", service.Current?.Id);
    service.DismissCurrent();
    Assert.Null(service.Current);

    // Remove e adiciona novamente o 3º favorito.
    await favorites.ToggleAsync("salve-rainha");
    var beforeReAdd = await service.CaptureUnlockedSnapshotAsync();
    await favorites.ToggleAsync("credo");
    await service.CheckForNewAchievementsAsync(beforeReAdd);

    Assert.Null(service.Current);
  }

  /// <summary>
  /// ClearAll encerra imediatamente toda a fila pendente.
  /// </summary>
  [Fact]
  public async Task ClearAll_limpa_fila_inteira()
  {
    var completions = new InMemoryRosaryCompletionStore();
    var favorites = new InMemoryFavoritesStore();
    var celebrated = new InMemoryAchievementCelebrationStore();
    var clock = new FixedClock(new DateOnly(2026, 12, 7));
    var service = new AchievementCelebrationService(completions, favorites, celebrated, clock);

    var before = await service.CaptureUnlockedSnapshotAsync();
    await completions.AddAsync(new LocalRosaryCompletion(Guid.NewGuid(), "SANTO_TERCO", "GOZOSOS", DateTimeOffset.UtcNow));
    await service.CheckForNewAchievementsAsync(before);

    Assert.NotNull(service.Current);
    service.ClearAll();

    Assert.Null(service.Current);
    Assert.Equal(0, service.CurrentIndex);
    Assert.Equal(0, service.TotalInBatch);
  }

  /// <summary>
  /// WebAchievementCelebrationStore persiste e recarrega IDs celebrados no localStorage.
  /// </summary>
  [Fact]
  public async Task Web_store_persiste_e_recarrega_ids_celebrados()
  {
    var js = new FakeLiturgStorageJsRuntime();
    var store = new WebAchievementCelebrationStore(js);

    await store.LoadAsync();
    Assert.Empty(store.CelebratedIds);

    await store.MarkCelebratedAsync(["primeiro-terco", "tesouro-oracoes"]);
    Assert.Equal(2, store.CelebratedIds.Count);

    var reloaded = new WebAchievementCelebrationStore(js);
    await reloaded.LoadAsync();
    Assert.Contains("primeiro-terco", reloaded.CelebratedIds);
    Assert.Contains("tesouro-oracoes", reloaded.CelebratedIds);
  }

  /// <summary>
  /// Concluir o 1º dia do Desafio da Bíblia enfileira a celebração de Primeiro Passo na Palavra sem duplicá-la em reavaliações.
  /// </summary>
  [Fact]
  public async Task Enfileira_conquista_do_desafio_da_biblia_sem_duplicar_celebracao()
  {
    var completions = new InMemoryRosaryCompletionStore();
    var favorites = new InMemoryFavoritesStore();
    var celebrated = new InMemoryAchievementCelebrationStore();
    var clock = new FixedClock(new DateOnly(2026, 12, 29));
    var activities = new InMemoryDevotionalActivityStore();
    var sessionStore = new InMemorySessionStore();
    var config = new Microsoft.Extensions.Configuration.ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = "https://api.liturg.test" })
      .Build();
    var http = new HttpClient(new EmptyOkHttpHandler());
    var accountApi = new AccountApiClient(http, config, sessionStore);
    var sync = new AccountSyncService(
      sessionStore,
      accountApi,
      favorites,
      new InMemoryPreferencesStore(),
      completions,
      activities);
    var accountSession = new AccountSessionService(sessionStore, accountApi, sync, new NoOpExternalAuthClient());
    var bibleApi = new BibleChallengeApiClient(http, config, sessionStore);
    var bibleState = new BibleChallengeAchievementsStateService(accountSession, bibleApi, activities, sync);

    var celebration = new AchievementCelebrationService(completions, favorites, celebrated, clock, bibleState);

    var cycleId = Guid.NewGuid();
    await bibleState.RecordDayCompletedAsync(
      cycleId,
      dayNumber: 1,
      completedOnDate: new DateOnly(2026, 12, 29),
      chapters: [new BibleDayChapterLabel("Gn", 1), new BibleDayChapterLabel("Gn", 3)],
      completedAtUtc: new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero),
      celebrationService: celebration,
      updatedSnapshot: new BibleChallengeAchievementsSnapshot(1, 1, 0, 0, 0, 0, 0));

    Assert.Single(activities.Entries);
    Assert.Equal(IDevotionalActivityStore.BibleChallengeKind, activities.Entries[0].ActivityKind);
    Assert.Equal("biblia-primeiro-passo", celebration.Current?.Id);
    Assert.Equal("Primeiro Passo na Palavra", celebration.Current?.Title);

    celebration.DismissCurrent();
    Assert.Null(celebration.Current);

    // Repetir a marcação do mesmo dia não duplica a atividade nem repete o modal celebrativo.
    await bibleState.RecordDayCompletedAsync(
      cycleId,
      dayNumber: 1,
      completedOnDate: new DateOnly(2026, 12, 29),
      chapters: [new BibleDayChapterLabel("Gn", 1), new BibleDayChapterLabel("Gn", 3)],
      completedAtUtc: new DateTimeOffset(2026, 12, 29, 12, 5, 0, TimeSpan.Zero),
      celebrationService: celebration,
      updatedSnapshot: new BibleChallengeAchievementsSnapshot(1, 1, 0, 0, 0, 0, 0));

    Assert.Single(activities.Entries);
    Assert.Null(celebration.Current);
  }

  private sealed class EmptyOkHttpHandler : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
      Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
      {
        Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json")
      });
  }

  private sealed class InMemoryDevotionalActivityStore : IDevotionalActivityStore
  {
    private readonly List<LocalDevotionalActivity> _entries = [];
    public long Version { get; private set; }
    public IReadOnlyList<LocalDevotionalActivity> Entries => _entries;
    public Task LoadAsync() => Task.CompletedTask;
    public Task AddAsync(LocalDevotionalActivity entry)
    {
      if (_entries.All(e => e.Id != entry.Id))
      {
        _entries.Add(entry);
      }
      return Task.CompletedTask;
    }
    public Task MergeRemoteAsync(long version, IReadOnlyList<LocalDevotionalActivity> remoteEntries)
    {
      Version = version;
      return Task.CompletedTask;
    }
  }

  private sealed class InMemorySessionStore : IAccountSessionStore
  {
    public string? Email => null;
    public string? DisplayName => null;
    public string? AccessToken => null;
    public string? RefreshToken => null;
    public bool IsAuthenticated => false;
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveSessionAsync(string accessToken, string refreshToken, string email, string displayName) => Task.CompletedTask;
    public Task ClearAsync() => Task.CompletedTask;
    public Task UpdateAccessAsync(string accessToken, string refreshToken) => Task.CompletedTask;
  }

  private sealed class InMemoryPreferencesStore : IUserPreferencesStore
  {
    public decimal ReadingScale => 1.0m;
    public Liturg.UI.Razor.Theme.LiturgAppearance Appearance => Liturg.UI.Razor.Theme.LiturgAppearance.Pergaminho;
    public bool HapticsEnabled => false;
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveAsync(decimal readingScale, Liturg.UI.Razor.Theme.LiturgAppearance appearance, bool hapticsEnabled) => Task.CompletedTask;
  }

  private sealed class NoOpExternalAuthClient : IExternalAuthProviderClient
  {
    public Task<Result<string>> AcquireIdTokenAsync(string provider, string clientId, CancellationToken cancellationToken) =>
      Task.FromResult(Result.Failure<string>(new Error("noop", "noop", ErrorType.Validation)));
  }

  private sealed class FixedClock(DateOnly today) : IClock
  {
    public DateOnly Today => today;
  }

  private sealed class InMemoryRosaryCompletionStore : IRosaryCompletionStore
  {
    private readonly List<LocalRosaryCompletion> _entries = [];

    public long Version => 0;

    public IReadOnlyList<LocalRosaryCompletion> Entries => _entries;

    public Task LoadAsync() => Task.CompletedTask;

    public Task AddAsync(LocalRosaryCompletion entry)
    {
      _entries.Add(entry);
      return Task.CompletedTask;
    }

    public Task MergeRemoteAsync(long version, IReadOnlyList<LocalRosaryCompletion> remoteEntries) => Task.CompletedTask;
  }

  private sealed class InMemoryFavoritesStore : IFavoritesStore
  {
    private readonly List<string> _ids = [];
    private DateOnly? _milestoneDate;

    public long Version => 0;

    public IReadOnlyList<string> PrayerIds => _ids;

    public DateOnly? MilestoneReachedDate => _milestoneDate;

    public Task LoadAsync() => Task.CompletedTask;

    public bool IsFavorite(string prayerId) => _ids.Contains(prayerId, StringComparer.Ordinal);

    public Task ToggleAsync(string prayerId)
    {
      if (_ids.Contains(prayerId, StringComparer.Ordinal))
      {
        _ids.Remove(prayerId);
      }
      else
      {
        _ids.Add(prayerId);
      }

      if (_ids.Count >= 3 && _milestoneDate is null)
      {
        _milestoneDate = new DateOnly(2026, 12, 7);
      }

      return Task.CompletedTask;
    }

    public Task ApplyRemoteAsync(long version, IReadOnlyList<string> prayerIds) => Task.CompletedTask;

    public Task SetVersionAsync(long version) => Task.CompletedTask;
  }

  private sealed class InMemoryAchievementCelebrationStore : IAchievementCelebrationStore
  {
    private readonly HashSet<string> _ids = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlySet<string> CelebratedIds => _ids;

    public Task LoadAsync() => Task.CompletedTask;

    public Task MarkCelebratedAsync(IEnumerable<string> achievementIds)
    {
      foreach (var id in achievementIds)
      {
        if (!string.IsNullOrWhiteSpace(id))
        {
          _ids.Add(id);
        }
      }

      return Task.CompletedTask;
    }
  }
}
