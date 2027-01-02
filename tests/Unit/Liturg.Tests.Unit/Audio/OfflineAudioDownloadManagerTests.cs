using System.Net;
using System.Text;
using Liturg.Client.Device.Storage;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Liturg.Client.Shared.Services;
using Liturg.SharedKernel;
using Microsoft.Extensions.Configuration;

namespace Liturg.Tests.Unit.Audio;

/// <summary>
/// Testes unitários para <see cref="OfflineAudioDownloadManager"/> e reprodução offline no <see cref="AudioPlayerCoordinator"/>
/// (download em lote, progresso, modo avião dentro de 7 dias, expiração > 7 dias e revogação automática — ADR-0057).
/// </summary>
public sealed class OfflineAudioDownloadManagerTests : IDisposable
{
  private readonly string _tempDir;
  private readonly LiturgSqliteDatabase _database;
  private readonly SqliteOfflineAudioStore _store;

  public OfflineAudioDownloadManagerTests()
  {
    _tempDir = Path.Combine(Path.GetTempPath(), $"liturg-offline-mgr-{Guid.NewGuid():N}");
    Directory.CreateDirectory(_tempDir);
    _database = new LiturgSqliteDatabase(Path.Combine(_tempDir, "liturg.db"));
    _store = new SqliteOfflineAudioStore(_database, Path.Combine(_tempDir, "audio_cache"));
  }

  [Fact]
  public async Task DownloadLiturgyWordAsync_baixa_todas_as_faixas_e_atualiza_resumo()
  {
    var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero));
    var snapshots = new InMemorySnapshotStore();
    var (accountSession, subscriptionState) = await CreateSessionAndSubscriptionAsync(
      isAuthenticated: true,
      hasActiveAccess: true,
      snapshots,
      clock);
    var api = new FakeAudioApiClient();
    var downloadHttp = new AudioDownloadHttpClient(new HttpClient(new FakeMediaDownloadHandler([0x49, 0x44, 0x33, 0x01, 0x02, 0x03])));

    using var manager = new OfflineAudioDownloadManager(api, downloadHttp, _store, snapshots, accountSession, subscriptionState, clock);

    var date = new DateOnly(2026, 12, 30);
    var result = await manager.DownloadLiturgyWordAsync(date);

    Assert.True(result.IsSuccess);
    Assert.Equal(3, result.Value);
    Assert.True(manager.IsLiturgyDownloaded(date));
    Assert.Equal(3, manager.Summary.TrackCount);
    Assert.Equal(18, manager.Summary.TotalBytes);
  }

  [Fact]
  public async Task Reproducao_offline_funciona_sem_rede_dentro_de_7_dias_e_bloqueia_e_limpa_apos_7_dias()
  {
    var baseTime = new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);
    var clock = new FixedTimeProvider(baseTime);
    var snapshots = new InMemorySnapshotStore();
    var (accountSession, subscriptionState) = await CreateSessionAndSubscriptionAsync(
      isAuthenticated: true,
      hasActiveAccess: true,
      snapshots,
      clock);
    var api = new FakeAudioApiClient();
    var downloadHttp = new AudioDownloadHttpClient(new HttpClient(new FakeMediaDownloadHandler([0x49, 0x44, 0x33, 0x10, 0x20])));

    using var manager = new OfflineAudioDownloadManager(api, downloadHttp, _store, snapshots, accountSession, subscriptionState, clock);
    var date = new DateOnly(2026, 12, 30);
    Assert.True((await manager.DownloadLiturgyWordAsync(date)).IsSuccess);

    // Simula entrada em modo avião (rede indisponível) 5 dias depois: snapshot ainda válido (<= 7 dias).
    clock.SetUtcNow(baseTime.AddDays(5));
    var (offlineSession, offlineSubscription) = await CreateSessionAndSubscriptionAsync(
      isAuthenticated: true,
      hasActiveAccess: false,
      snapshots,
      clock,
      simulateOffline: true);

    using var offlineManager = new OfflineAudioDownloadManager(api, downloadHttp, _store, snapshots, offlineSession, offlineSubscription, clock);
    var playback = new FakeMobileAudioPlaybackService();
    using var coordinator = new AudioPlayerCoordinator(api, playback, offlineSession, offlineSubscription, _store, offlineManager, clock);

    await coordinator.PlayLiturgyWordAsync(date, startSectionKey: "Gospel");

    Assert.True(playback.State.HasActivePlaylist);
    Assert.Equal(2, playback.State.CurrentTrackIndex);
    Assert.True(playback.State.CurrentTrack!.IsLocalFile);
    Assert.True(File.Exists(playback.State.CurrentTrack.AudioUrl));
    Assert.Equal(1, api.LiturgyCalls); // Apenas a chamada do download; zero chamadas online no play offline!

    // Avança para 7 dias + 1 minuto sem revalidação: bloqueia reprodução offline e limpa audio_cache/.
    clock.SetUtcNow(baseTime.AddDays(7).AddMinutes(1));
    await coordinator.StopAndClearAsync();
    await coordinator.PlayLiturgyWordAsync(date);

    Assert.False(playback.State.HasActivePlaylist);
    Assert.False(string.IsNullOrWhiteSpace(coordinator.LastErrorMessage));
    Assert.Equal(0, (await _store.GetSummaryAsync()).TrackCount);
    Assert.Empty(Directory.EnumerateFiles(_store.CacheDirectory));
  }

  [Fact]
  public async Task Revogacao_de_assinatura_limpa_automaticamente_arquivos_baixados()
  {
    var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero));
    var snapshots = new InMemorySnapshotStore();
    var (accountSession, subscriptionState) = await CreateSessionAndSubscriptionAsync(
      isAuthenticated: true,
      hasActiveAccess: true,
      snapshots,
      clock);
    var api = new FakeAudioApiClient();
    var downloadHttp = new AudioDownloadHttpClient(new HttpClient(new FakeMediaDownloadHandler([0x49, 0x44, 0x33, 0xAA])));

    using var manager = new OfflineAudioDownloadManager(api, downloadHttp, _store, snapshots, accountSession, subscriptionState, clock);
    Assert.True((await manager.DownloadBibleDayAsync(1)).IsSuccess);
    Assert.Equal(2, (await _store.GetSummaryAsync()).TrackCount);

    // Simula revogação imediata da assinatura (403 ou revalidação inativa).
    subscriptionState.MarkAccessRevoked();
    await Task.Delay(80);

    Assert.Equal(0, (await _store.GetSummaryAsync()).TrackCount);
    Assert.Empty(Directory.EnumerateFiles(_store.CacheDirectory));
  }

  private static async Task<(AccountSessionService, SubscriptionStateService)> CreateSessionAndSubscriptionAsync(
    bool isAuthenticated,
    bool hasActiveAccess,
    IOfflineSubscriptionSnapshotStore snapshotStore,
    TimeProvider timeProvider,
    bool simulateOffline = false)
  {
    var config = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = "https://api.liturg.test" })
      .Build();

    var sessionStore = new InMemoryAccountSessionStore(isAuthenticated ? "access-token" : null);
    var httpClient = new HttpClient(new StubSubscriptionHttpHandler(hasActiveAccess, simulateOffline))
    {
      BaseAddress = new Uri("https://api.liturg.test/")
    };

    var accountApi = new AccountApiClient(httpClient, config, sessionStore);
    var accountSync = new AccountSyncService(
      sessionStore,
      accountApi,
      new NullFavoritesStore(),
      new NullUserPreferencesStore(),
      new NullRosaryCompletionStore(),
      new NullDevotionalActivityStore());

    var accountSession = new AccountSessionService(
      sessionStore,
      accountApi,
      accountSync,
      new NullExternalAuthProviderClient());
    await accountSession.InitializeAsync();

    var subscriptionsApi = new SubscriptionsApiClient(httpClient, config, sessionStore);
    var subscriptionState = new SubscriptionStateService(
      accountSession,
      subscriptionsApi,
      new NullSubscriptionPurchaseClient(),
      snapshotStore,
      timeProvider);

    if (isAuthenticated)
    {
      await subscriptionState.RefreshAsync(CancellationToken.None);
    }

    return (accountSession, subscriptionState);
  }

  public void Dispose()
  {
    try
    {
      if (Directory.Exists(_tempDir))
      {
        Directory.Delete(_tempDir, recursive: true);
      }
    }
    catch
    {
      // Melhor esforço.
    }
  }

  private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
  {
    private DateTimeOffset _utcNow = utcNow;
    public void SetUtcNow(DateTimeOffset value) => _utcNow = value;
    public override DateTimeOffset GetUtcNow() => _utcNow;
  }

  private sealed class InMemorySnapshotStore : IOfflineSubscriptionSnapshotStore
  {
    private OfflineSubscriptionSnapshot? _snapshot;
    public Task<OfflineSubscriptionSnapshot?> GetAsync(CancellationToken ct = default) => Task.FromResult(_snapshot);
    public Task SaveAsync(OfflineSubscriptionSnapshot snapshot, CancellationToken ct = default)
    {
      _snapshot = snapshot;
      return Task.CompletedTask;
    }
    public Task ClearAsync(CancellationToken ct = default)
    {
      _snapshot = null;
      return Task.CompletedTask;
    }
  }

  private sealed class FakeMediaDownloadHandler(byte[] payload) : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
      // Garante que o download direto ao MinIO nunca envia cabeçalho Authorization.
      Assert.Null(request.Headers.Authorization);
      var response = new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new ByteArrayContent(payload)
      };
      return Task.FromResult(response);
    }
  }

  private sealed class FakeAudioApiClient : IAudioApiClient
  {
    public int LiturgyCalls { get; private set; }
    public int BibleDayCalls { get; private set; }

    public Task<Result<FreeVoiceSampleJson>> GetFreeSampleAsync(CancellationToken ct = default) =>
      Task.FromResult(Result.Success(new FreeVoiceSampleJson(
        Guid.NewGuid(), "Amostra", "https://media.liturg.test/sample.mp3", DateTimeOffset.UtcNow.AddMinutes(15), 15, 120_000, "audio/mpeg")));

    public Task<Result<LiturgyWordAudioPlaylistJson>> GetLiturgyWordPlaylistAsync(DateOnly date, CancellationToken ct = default)
    {
      LiturgyCalls++;
      var dateKey = date.ToString("yyyy-MM-dd");
      return Task.FromResult(Result.Success(new LiturgyWordAudioPlaylistJson(
        dateKey,
        "Oitava do Natal",
        [
          new AudioTrackJson(Guid.NewGuid(), $"liturgy:{dateKey}:first", "FirstReading", "Primeira Leitura", "https://media.liturg.test/1.mp3", DateTimeOffset.UtcNow.AddMinutes(15), 60, 1000, "audio/mpeg", true),
          new AudioTrackJson(Guid.NewGuid(), $"liturgy:{dateKey}:psalm", "Psalm", "Salmo Responsorial", "https://media.liturg.test/2.mp3", DateTimeOffset.UtcNow.AddMinutes(15), 45, 1000, "audio/mpeg", true),
          new AudioTrackJson(Guid.NewGuid(), $"liturgy:{dateKey}:gospel", "Gospel", "Evangelho", "https://media.liturg.test/3.mp3", DateTimeOffset.UtcNow.AddMinutes(15), 90, 1000, "audio/mpeg", true)
        ])));
    }

    public Task<Result<AudioTrackJson>> GetBibleChapterAsync(int canonicalIndex, CancellationToken ct = default) =>
      Task.FromResult(Result.Success(new AudioTrackJson(
        Guid.NewGuid(), $"bible:chapter:{canonicalIndex}", $"chapter-{canonicalIndex}", $"Capítulo {canonicalIndex}", "https://media.liturg.test/ch.mp3", DateTimeOffset.UtcNow.AddMinutes(15), 120, 1000, "audio/mpeg", true)));

    public Task<Result<BibleDayAudioPlaylistJson>> GetBibleDayPlaylistAsync(int dayNumber, CancellationToken ct = default)
    {
      BibleDayCalls++;
      return Task.FromResult(Result.Success(new BibleDayAudioPlaylistJson(
        dayNumber,
        new DateOnly(2026, 12, 30),
        [
          new AudioTrackJson(Guid.NewGuid(), "bible:chapter:1", "chapter-1", "Gênesis 1", "https://media.liturg.test/c1.mp3", DateTimeOffset.UtcNow.AddMinutes(15), 120, 1000, "audio/mpeg", true),
          new AudioTrackJson(Guid.NewGuid(), "bible:chapter:2", "chapter-2", "Gênesis 2", "https://media.liturg.test/c2.mp3", DateTimeOffset.UtcNow.AddMinutes(15), 110, 1000, "audio/mpeg", true)
        ])));
    }
  }

  private sealed class FakeMobileAudioPlaybackService : IAudioPlaybackService
  {
    public AudioPlayerState State { get; private set; } = AudioPlayerState.Empty;
    public bool SupportsOfflineDownload => true;
    public event Action? StateChanged;
    public event Func<AudioTrackItem, CancellationToken, Task<Result<AudioTrackItem>>>? TrackUrlRefreshRequested { add { } remove { } }

    public Task LoadPlaylistAsync(IReadOnlyList<AudioTrackItem> tracks, int startIndex = 0, bool isSampleMode = false, bool autoPlay = true, CancellationToken ct = default)
    {
      State = State with
      {
        Playlist = tracks.ToArray(),
        CurrentTrackIndex = Math.Clamp(startIndex, 0, Math.Max(0, tracks.Count - 1)),
        IsPlaying = autoPlay,
        IsSampleMode = isSampleMode
      };
      StateChanged?.Invoke();
      return Task.CompletedTask;
    }

    public Task PlayAsync(CancellationToken ct = default) { State = State with { IsPlaying = true }; StateChanged?.Invoke(); return Task.CompletedTask; }
    public Task PauseAsync(CancellationToken ct = default) { State = State with { IsPlaying = false }; StateChanged?.Invoke(); return Task.CompletedTask; }
    public Task SeekAsync(double positionSeconds, CancellationToken ct = default) => Task.CompletedTask;
    public Task SkipRelativeAsync(double deltaSeconds, CancellationToken ct = default) => Task.CompletedTask;
    public Task NextTrackAsync(CancellationToken ct = default) => Task.CompletedTask;
    public Task PreviousTrackAsync(CancellationToken ct = default) => Task.CompletedTask;
    public Task SetPlaybackRateAsync(double rate, CancellationToken ct = default) => Task.CompletedTask;
    public Task StopAndClearAsync(CancellationToken ct = default) { State = AudioPlayerState.Empty; StateChanged?.Invoke(); return Task.CompletedTask; }
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
  }

  private sealed class StubSubscriptionHttpHandler(bool hasActiveAccess, bool simulateOffline) : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
      if (simulateOffline)
      {
        throw new HttpRequestException("Sem conexão (modo avião simulado).");
      }

      if (request.RequestUri?.AbsolutePath.Contains("/assinaturas/atual", StringComparison.OrdinalIgnoreCase) != true)
      {
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
      }

      var json = hasActiveAccess
        ? """{"hasActiveAccess":true,"status":"Active","provider":"stripe","planCode":"liturg_mensal","currentPeriodEndUtc":"2027-01-30T00:00:00Z"}"""
        : """{"hasActiveAccess":false,"status":null,"provider":null,"planCode":null,"currentPeriodEndUtc":null}""";

      return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
      });
    }
  }

  private sealed class InMemoryAccountSessionStore(string? token) : IAccountSessionStore
  {
    public string? Email => IsAuthenticated ? "assinante@liturg.app" : null;
    public string? DisplayName => IsAuthenticated ? "Assinante" : null;
    public string? AccessToken => token;
    public string? RefreshToken => null;
    public bool IsAuthenticated => !string.IsNullOrWhiteSpace(token);
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveSessionAsync(string accessToken, string refreshToken, string email, string displayName) => Task.CompletedTask;
    public Task ClearAsync() => Task.CompletedTask;
    public Task UpdateAccessAsync(string accessToken, string refreshToken) => Task.CompletedTask;
  }

  private sealed class NullFavoritesStore : IFavoritesStore
  {
    public long Version => 0;
    public IReadOnlyList<string> PrayerIds => [];
    public Task LoadAsync() => Task.CompletedTask;
    public bool IsFavorite(string prayerId) => false;
    public Task ToggleAsync(string prayerId) => Task.CompletedTask;
    public Task ApplyRemoteAsync(long version, IReadOnlyList<string> prayerIds) => Task.CompletedTask;
    public Task SetVersionAsync(long version) => Task.CompletedTask;
  }

  private sealed class NullRosaryCompletionStore : IRosaryCompletionStore
  {
    public long Version => 0;
    public IReadOnlyList<LocalRosaryCompletion> Entries => [];
    public Task LoadAsync() => Task.CompletedTask;
    public Task AddAsync(LocalRosaryCompletion entry) => Task.CompletedTask;
    public Task MergeRemoteAsync(long version, IReadOnlyList<LocalRosaryCompletion> entries) => Task.CompletedTask;
  }

  private sealed class NullDevotionalActivityStore : IDevotionalActivityStore
  {
    public long Version => 0;
    public IReadOnlyList<LocalDevotionalActivity> Entries => [];
    public Task LoadAsync() => Task.CompletedTask;
    public Task AddAsync(LocalDevotionalActivity entry) => Task.CompletedTask;
    public Task MergeRemoteAsync(long version, IReadOnlyList<LocalDevotionalActivity> entries) => Task.CompletedTask;
  }

  private sealed class NullUserPreferencesStore : IUserPreferencesStore
  {
    public decimal ReadingScale => 1.0m;
    public Liturg.UI.Razor.Theme.LiturgAppearance Appearance => Liturg.UI.Razor.Theme.LiturgAppearance.Sistema;
    public bool HapticsEnabled => true;
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveAsync(decimal readingScale, Liturg.UI.Razor.Theme.LiturgAppearance appearance, bool hapticsEnabled) => Task.CompletedTask;
  }

  private sealed class NullExternalAuthProviderClient : IExternalAuthProviderClient
  {
    public Task<Result<string>> AcquireIdTokenAsync(string provider, string clientId, CancellationToken ct) =>
      Task.FromResult(Result.Failure<string>(new Error("unsupported", "unsupported", ErrorType.Validation)));
  }

  private sealed class NullSubscriptionPurchaseClient : ISubscriptionPurchaseClient
  {
    public bool IsSupported => false;
    public bool UsesServerPlanCatalog => false;
    public Task<Result<SubscriptionPurchaseOutcome>> StartSubscriptionAsync(string? planCode, string? returnPath, CancellationToken ct) =>
      Task.FromResult(Result.Failure<SubscriptionPurchaseOutcome>(new Error("unsupported", "unsupported", ErrorType.Validation)));
    public Task<Result<SubscriptionPurchaseOutcome>> RestoreSubscriptionAsync(CancellationToken ct) =>
      Task.FromResult(Result.Failure<SubscriptionPurchaseOutcome>(new Error("unsupported", "unsupported", ErrorType.Validation)));
  }
}
