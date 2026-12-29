using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Liturg.Client.Shared.Services;
using Liturg.SharedKernel;
using Liturg.UI.Razor.Models;
using Liturg.UI.Razor.Theme;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Testes unitários do serviço <see cref="BibleChallengeService"/> cobrindo cache offline, pré-carregamento e atalhos.
/// </summary>
public sealed class BibleChallengeServiceTests
{
  /// <summary>
  /// Quando offline, reconstrói a leitura do dia a partir do cache local retornando ContentOriginKind.CatalogoOffline.
  /// </summary>
  [Fact]
  public async Task GetDayReadingAsync_offline_usa_cache_local_e_sinaliza_modo_offline()
  {
    var cache = new InMemoryBibleChapterCacheStore();
    var chapter1 = CreateChapter(1, "Gn", "Gênesis", 1);
    await cache.SaveAsync(chapter1);

    var api = new StubBibleApiClient
    {
      OnGetDayReading = _ => Result.Failure<BibleDayReadingJson>(
        new Error(BibleChallengeApiClient.OfflineErrorCode, "Offline", ErrorType.ExternalFailure))
    };

    using var service = CreateService(api, cache, isAuthenticated: true);
    var summary = new BibleChallengeScheduleDayJson(
      DayNumber: 1,
      ScheduledDate: new DateOnly(2026, 12, 29),
      TotalVerses: 31,
      CompletedChapters: 0,
      TotalChapters: 1,
      IsCompleted: false,
      Chapters:
      [
        new BibleChallengeDayChapterRefJson(1, 1, "Gn", "Gênesis", 1, 31, false, null)
      ]);

    var result = await service.GetDayReadingAsync(1, summary, preloadNextDays: false);

    Assert.True(result.IsSuccess);
    Assert.Equal(ContentOriginKind.CatalogoOffline, result.Value.Origin);
    Assert.Single(result.Value.Reading.Chapters);
    Assert.Equal("Gênesis", result.Value.Reading.Chapters[0].Chapter.BookName);
  }

  /// <summary>
  /// Em leitura online bem-sucedida, grava os capítulos no cache local e retorna ContentOriginKind.AoVivo.
  /// </summary>
  [Fact]
  public async Task GetDayReadingAsync_online_persiste_capitulos_no_cache_e_retorna_ao_vivo()
  {
    var cache = new InMemoryBibleChapterCacheStore();
    var chapter1 = CreateChapter(1, "Gn", "Gênesis", 1);
    var dayReading = new BibleDayReadingJson(
      Guid.NewGuid(),
      1,
      new DateOnly(2026, 12, 29),
      31,
      false,
      [new BibleDayChapterContentJson(chapter1, false, null)]);

    var api = new StubBibleApiClient
    {
      OnGetDayReading = _ => Result.Success(dayReading)
    };

    using var service = CreateService(api, cache, isAuthenticated: true);
    var result = await service.GetDayReadingAsync(1, preloadNextDays: false);

    Assert.True(result.IsSuccess);
    Assert.Equal(ContentOriginKind.AoVivo, result.Value.Origin);
    Assert.True(await cache.ContainsAsync(1));
  }

  /// <summary>
  /// BuildShortcutModel exibe convite discreto para visitante e leitura do dia para usuário com ciclo ativo.
  /// </summary>
  [Fact]
  public async Task BuildShortcutModel_adapta_texto_para_ciclo_ativo()
  {
    var cache = new InMemoryBibleChapterCacheStore();
    var cycleId = Guid.NewGuid();
    var active = new ActiveBibleChallengeJson(
      HasActiveChallenge: true,
      ActiveCycle: new BibleChallengeCycleSummaryJson(
        cycleId, "Active", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31),
        1, 0, 10, 1301, 0.8, DateTimeOffset.UtcNow, null, null),
      Pace: new BibleChallengePaceJson("EmDia", 0, 0, 3, 365, 3, 3, false),
      TodayReading: new BibleChallengeScheduleDayJson(
        4, new DateOnly(2026, 1, 4), 85, 0, 3, false,
        [
          new BibleChallengeDayChapterRefJson(10, 1, "Gn", "Gênesis", 10, 32, false, null),
          new BibleChallengeDayChapterRefJson(11, 1, "Gn", "Gênesis", 11, 32, false, null),
          new BibleChallengeDayChapterRefJson(12, 1, "Gn", "Gênesis", 12, 21, false, null)
        ]),
      TestamentProgress: [],
      BookProgress: [],
      PreviousCyclesCount: 0,
      CompletedCyclesCount: 0,
      AchievementsSummary: new BibleChallengeAchievementsSummaryJson(3, 3, 0, 0, 0, 0, 0));

    var api = new StubBibleApiClient
    {
      OnGetActiveChallenge = _ => Result.Success(active)
    };

    using var service = CreateService(api, cache, isAuthenticated: true);
    var before = service.BuildShortcutModel();
    Assert.False(before.HasActiveChallenge);

    await service.RefreshChallengeAsync();
    var after = service.BuildShortcutModel();
    Assert.True(after.HasActiveChallenge);
    Assert.Equal("Dia 4 · Gn 10–12", after.Title);
  }

  private static BibleChapterTextJson CreateChapter(int canonicalIndex, string abbr, string name, int num) =>
    new(
      canonicalIndex, 1, abbr, name, num, 2,
      "v1", "Bíblia Sagrada Católica", $"hash-{canonicalIndex}",
      [
        new BibleVerseJson(1, "No princípio, Deus criou o céu e a terra."),
        new BibleVerseJson(2, "A terra estava sem forma e vazia.")
      ]);

  private static BibleChallengeService CreateService(
    IBibleChallengeApiClient api,
    IBibleChapterCacheStore cache,
    bool isAuthenticated)
  {
    var sessionStore = new FakeSessionStore(isAuthenticated);
    var clock = new FixedClock(new DateOnly(2026, 12, 29));
    var http = new HttpClient();
    var config = new Microsoft.Extensions.Configuration.ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = "https://api.liturg.local" })
      .Build();
    var accountApi = new AccountApiClient(http, config, sessionStore);
    var favorites = new InMemoryFavoritesStore();
    var completions = new InMemoryRosaryCompletionStore();
    var activities = new InMemoryDevotionalActivityStore();
    var prefs = new InMemoryPreferencesStore();
    var sync = new AccountSyncService(sessionStore, accountApi, favorites, prefs, completions, activities);
    var externalAuth = new FakeExternalAuthClient();
    var accountSession = new AccountSessionService(sessionStore, accountApi, sync, externalAuth);
    var achState = new BibleChallengeAchievementsStateService(accountSession, api, activities, sync);
    var celebrations = new AchievementCelebrationService(
      completions,
      favorites,
      new InMemoryCelebrationStore(),
      clock,
      achState);

    return new BibleChallengeService(api, cache, accountSession, achState, celebrations, clock);
  }

  private sealed class InMemoryBibleChapterCacheStore : IBibleChapterCacheStore
  {
    private readonly Dictionary<int, BibleChapterTextJson> _items = [];
    public int MaxCachedChapters => 28;
    public int PreloadDaysAhead => 3;
    public Task<BibleChapterTextJson?> TryGetAsync(int canonicalIndex, CancellationToken ct = default) =>
      Task.FromResult(_items.TryGetValue(canonicalIndex, out var v) ? v : null);
    public Task SaveAsync(BibleChapterTextJson chapter, CancellationToken ct = default)
    {
      _items[chapter.CanonicalIndex] = chapter;
      return Task.CompletedTask;
    }
    public Task SaveManyAsync(IEnumerable<BibleChapterTextJson> chapters, CancellationToken ct = default)
    {
      foreach (var c in chapters) _items[c.CanonicalIndex] = c;
      return Task.CompletedTask;
    }
    public Task<bool> ContainsAsync(int canonicalIndex, CancellationToken ct = default) =>
      Task.FromResult(_items.ContainsKey(canonicalIndex));
  }

  private sealed class StubBibleApiClient : IBibleChallengeApiClient
  {
    public Func<DateOnly?, Result<ActiveBibleChallengeJson>>? OnGetActiveChallenge { get; set; }
    public Func<int, Result<BibleDayReadingJson>>? OnGetDayReading { get; set; }

    public Task<Result<BibleChallengeAchievementsSnapshot>> GetAchievementsSummaryAsync(CancellationToken ct = default) =>
      Task.FromResult(Result.Success(BibleChallengeAchievementsSnapshot.Empty));
    public Task<Result<ActiveBibleChallengeJson>> GetActiveChallengeAsync(DateOnly? referenceDate = null, CancellationToken ct = default) =>
      Task.FromResult(OnGetActiveChallenge?.Invoke(referenceDate) ?? Result.Failure<ActiveBibleChallengeJson>(new Error("stub", "stub", ErrorType.NotFound)));
    public Task<Result<ActiveBibleChallengeJson>> StartChallengeAsync(DateOnly? startDate = null, DateOnly? referenceDate = null, CancellationToken ct = default) =>
      Task.FromResult(Result.Failure<ActiveBibleChallengeJson>(new Error("stub", "stub", ErrorType.NotFound)));
    public Task<Result<RestartBibleChallengeResultJson>> RestartChallengeAsync(DateOnly? startDate = null, DateOnly? referenceDate = null, CancellationToken ct = default) =>
      Task.FromResult(Result.Failure<RestartBibleChallengeResultJson>(new Error("stub", "stub", ErrorType.NotFound)));
    public Task<Result<BibleChallengeScheduleJson>> GetScheduleAsync(int? page = null, int? pageSize = null, string? status = null, CancellationToken ct = default) =>
      Task.FromResult(Result.Failure<BibleChallengeScheduleJson>(new Error("stub", "stub", ErrorType.NotFound)));
    public Task<Result<BibleDayReadingJson>> GetDayReadingAsync(int dayNumber, CancellationToken ct = default) =>
      Task.FromResult(OnGetDayReading?.Invoke(dayNumber) ?? Result.Failure<BibleDayReadingJson>(new Error("stub", "stub", ErrorType.NotFound)));
    public Task<Result<BibleChapterTextJson>> GetChapterTextAsync(int canonicalIndex, CancellationToken ct = default) =>
      Task.FromResult(Result.Failure<BibleChapterTextJson>(new Error("stub", "stub", ErrorType.NotFound)));
    public Task<Result<ChapterCompletionUpdateJson>> SetChapterCompletionAsync(int canonicalIndex, bool isCompleted, DateOnly? completedOnDate = null, CancellationToken ct = default) =>
      Task.FromResult(Result.Failure<ChapterCompletionUpdateJson>(new Error("stub", "stub", ErrorType.NotFound)));
    public Task<Result<CompleteChallengeDayResultJson>> CompleteDayAsync(int dayNumber, DateOnly? completedOnDate = null, CancellationToken ct = default) =>
      Task.FromResult(Result.Failure<CompleteChallengeDayResultJson>(new Error("stub", "stub", ErrorType.NotFound)));
    public Task<Result<RecalculatePaceResultJson>> RecalculatePaceAsync(DateOnly? newTargetEndDate = null, DateOnly? referenceDate = null, bool previewOnly = false, CancellationToken ct = default) =>
      Task.FromResult(Result.Failure<RecalculatePaceResultJson>(new Error("stub", "stub", ErrorType.NotFound)));
    public Task<Result<IReadOnlyList<BibleChallengeCycleSummaryJson>>> ListCyclesAsync(CancellationToken ct = default) =>
      Task.FromResult(Result.Success<IReadOnlyList<BibleChallengeCycleSummaryJson>>([]));
  }

  private sealed class FixedClock(DateOnly today) : IClock
  {
    public DateOnly Today => today;
  }

  private sealed class FakeSessionStore(bool isAuthenticated) : IAccountSessionStore
  {
    public bool IsAuthenticated => isAuthenticated;
    public string? AccessToken => isAuthenticated ? "jwt" : null;
    public string? RefreshToken => isAuthenticated ? "ref" : null;
    public string? Email => isAuthenticated ? "fiel@liturg.app" : null;
    public string? DisplayName => isAuthenticated ? "Fiel" : null;
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveSessionAsync(string accessToken, string refreshToken, string email, string displayName) => Task.CompletedTask;
    public Task ClearAsync() => Task.CompletedTask;
    public Task UpdateAccessAsync(string accessToken, string refreshToken) => Task.CompletedTask;
  }

  private sealed class FakeExternalAuthClient : IExternalAuthProviderClient
  {
    public Task<Result<string>> AcquireIdTokenAsync(string provider, string clientId, CancellationToken ct = default) =>
      Task.FromResult(Result.Failure<string>(new Error("cancelled", "cancelado", ErrorType.Validation)));
  }

  private sealed class InMemoryFavoritesStore : IFavoritesStore
  {
    public IReadOnlyList<string> PrayerIds { get; } = [];
    public long Version => 0;
    public Task LoadAsync() => Task.CompletedTask;
    public bool IsFavorite(string prayerId) => false;
    public Task ToggleAsync(string prayerId) => Task.CompletedTask;
    public Task ApplyRemoteAsync(long version, IReadOnlyList<string> prayerIds) => Task.CompletedTask;
    public Task SetVersionAsync(long version) => Task.CompletedTask;
  }

  private sealed class InMemoryRosaryCompletionStore : IRosaryCompletionStore
  {
    public IReadOnlyList<LocalRosaryCompletion> Entries { get; } = [];
    public long Version => 0;
    public Task LoadAsync() => Task.CompletedTask;
    public Task AddAsync(LocalRosaryCompletion entry) => Task.CompletedTask;
    public Task MergeRemoteAsync(long version, IReadOnlyList<LocalRosaryCompletion> remoteEntries) => Task.CompletedTask;
  }

  private sealed class InMemoryDevotionalActivityStore : IDevotionalActivityStore
  {
    private readonly List<LocalDevotionalActivity> _entries = [];
    public IReadOnlyList<LocalDevotionalActivity> Entries => _entries;
    public long Version => 0;
    public Task LoadAsync() => Task.CompletedTask;
    public Task AddAsync(LocalDevotionalActivity entry)
    {
      if (_entries.All(e => e.Id != entry.Id)) _entries.Add(entry);
      return Task.CompletedTask;
    }
    public Task MergeRemoteAsync(long version, IReadOnlyList<LocalDevotionalActivity> remoteEntries) => Task.CompletedTask;
  }

  private sealed class InMemoryPreferencesStore : IUserPreferencesStore
  {
    public decimal ReadingScale => 1.0m;
    public LiturgAppearance Appearance => LiturgAppearance.Sistema;
    public bool HapticsEnabled => true;
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveAsync(decimal scale, LiturgAppearance appearance, bool hapticsEnabled) => Task.CompletedTask;
  }

  private sealed class InMemoryCelebrationStore : IAchievementCelebrationStore
  {
    public IReadOnlySet<string> CelebratedIds { get; } = new HashSet<string>();
    public Task LoadAsync() => Task.CompletedTask;
    public Task MarkCelebratedAsync(IEnumerable<string> achievementIds) => Task.CompletedTask;
  }
}
