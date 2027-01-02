using System.Net;
using System.Text;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Liturg.Client.Shared.Services;
using Liturg.SharedKernel;
using Microsoft.Extensions.Configuration;

namespace Liturg.Tests.Unit.Audio;

/// <summary>
/// Testes unitários para <see cref="AudioPlayerCoordinator"/> (paywall para gratuitos, amostra de 15s,
/// playlist de Liturgia/Bíblia, revogação por 403 e renovação automática de Presigned URLs).
/// </summary>
public sealed class AudioPlayerCoordinatorTests
{
  [Fact]
  public async Task PlayLiturgyWordAsync_sem_assinatura_abre_paywall_sem_chamar_api_paga()
  {
    var api = new FakeAudioApiClient();
    var playback = new FakeAudioPlaybackService();
    using var coordinator = await CreateCoordinatorAsync(api, playback, isAuthenticated: true, hasActiveSubscription: false);

    await coordinator.PlayLiturgyWordAsync(new DateOnly(2026, 12, 30));

    Assert.True(coordinator.IsPaywallOpen);
    Assert.Equal(0, api.LiturgyCalls);
    Assert.False(playback.State.HasActivePlaylist);
  }

  [Fact]
  public async Task ToggleFreeSampleAsync_carrega_amostra_em_modo_sample_sem_exigir_assinatura()
  {
    var api = new FakeAudioApiClient();
    var playback = new FakeAudioPlaybackService();
    using var coordinator = await CreateCoordinatorAsync(api, playback, isAuthenticated: false, hasActiveSubscription: false);

    await coordinator.ToggleFreeSampleAsync();

    Assert.Equal(1, api.SampleCalls);
    Assert.True(playback.State.HasActivePlaylist);
    Assert.True(playback.State.IsSampleMode);
    Assert.True(playback.State.IsPlaying);
  }

  [Fact]
  public async Task PlayLiturgyWordAsync_assinante_ativo_carrega_playlist_e_posiciona_na_secao_solicitada()
  {
    var api = new FakeAudioApiClient();
    var playback = new FakeAudioPlaybackService();
    using var coordinator = await CreateCoordinatorAsync(api, playback, isAuthenticated: true, hasActiveSubscription: true);

    var date = new DateOnly(2026, 12, 30);
    await coordinator.PlayLiturgyWordAsync(date, startSectionKey: "Gospel");

    Assert.False(coordinator.IsPaywallOpen);
    Assert.Equal(1, api.LiturgyCalls);
    Assert.Equal(3, playback.State.Playlist.Count);
    Assert.Equal(2, playback.State.CurrentTrackIndex);
    Assert.Equal("Gospel", coordinator.GetActiveLiturgySectionKey(date));
  }

  [Fact]
  public async Task PlayBibleChapterAsync_quando_api_retorna_403_revoga_assinatura_e_abre_paywall()
  {
    var api = new FakeAudioApiClient
    {
      NextChapterFailure = new Error(
        AudioClientErrors.InactiveSubscriptionCode,
        "Assinatura expirada.",
        ErrorType.Forbidden)
    };
    var playback = new FakeAudioPlaybackService();
    using var coordinator = await CreateCoordinatorAsync(api, playback, isAuthenticated: true, hasActiveSubscription: true);

    await coordinator.PlayBibleChapterAsync(1, "Gênesis 1");

    Assert.False(coordinator.HasActiveSubscription);
    Assert.True(coordinator.IsPaywallOpen);
  }

  [Fact]
  public async Task TrackUrlRefreshRequested_renova_presigned_url_da_faixa_ativa()
  {
    var api = new FakeAudioApiClient();
    var playback = new FakeAudioPlaybackService();
    using var coordinator = await CreateCoordinatorAsync(api, playback, isAuthenticated: true, hasActiveSubscription: true);

    await coordinator.PlayBibleChapterAsync(1, "Gênesis 1");
    var firstUrl = playback.State.CurrentTrack!.AudioUrl;

    var refreshed = await playback.SimulateTrackUrlRefreshAsync();

    Assert.True(refreshed.IsSuccess);
    Assert.NotEqual(firstUrl, refreshed.Value.AudioUrl);
    Assert.Equal(2, api.ChapterCalls);
  }

  [Fact]
  public async Task PlayBibleDayAsync_com_capitulos_conhecidos_resolve_apenas_primeiro_e_deixa_demais_lazy()
  {
    var api = new FakeAudioApiClient();
    var playback = new FakeAudioPlaybackService();
    using var coordinator = await CreateCoordinatorAsync(api, playback, isAuthenticated: true, hasActiveSubscription: true);

    await coordinator.PlayBibleDayAsync(
      dayNumber: 1,
      knownChapters:
      [
        new BibleDayChapterAudioDescriptor(1, "Gênesis 1"),
        new BibleDayChapterAudioDescriptor(2, "Gênesis 2"),
        new BibleDayChapterAudioDescriptor(3, "Gênesis 3")
      ]);

    Assert.Equal(0, api.DayPlaylistCalls);
    Assert.Equal(1, api.ChapterCalls);
    Assert.Equal(3, playback.State.Playlist.Count);
    Assert.Equal(0, playback.State.CurrentTrackIndex);
    Assert.False(string.IsNullOrWhiteSpace(playback.State.Playlist[0].AudioUrl));
    Assert.Equal("Gênesis 1", playback.State.Playlist[0].Title);
    Assert.Equal(string.Empty, playback.State.Playlist[1].AudioUrl);
    Assert.Equal(DateTimeOffset.MinValue, playback.State.Playlist[1].ExpiresAtUtc);
    Assert.Equal("Gênesis 2", playback.State.Playlist[1].Title);
    Assert.Equal(string.Empty, playback.State.Playlist[2].AudioUrl);

    // Ao solicitar refresh da 2ª faixa (lazy), resolve apenas o capítulo 2 via GetBibleChapterAsync.
    var resolvedSecond = await playback.SimulateTrackUrlRefreshAsync(playback.State.Playlist[1]);

    Assert.True(resolvedSecond.IsSuccess);
    Assert.Equal(0, api.DayPlaylistCalls);
    Assert.Equal(2, api.ChapterCalls);
    Assert.Equal("bible:chapter:2", resolvedSecond.Value.ResourceKey);
    Assert.False(string.IsNullOrWhiteSpace(resolvedSecond.Value.AudioUrl));
  }

  [Fact]
  public async Task CyclePlaybackRateAsync_alterna_entre_velocidades_suportadas()
  {
    var api = new FakeAudioApiClient();
    var playback = new FakeAudioPlaybackService();
    using var coordinator = await CreateCoordinatorAsync(api, playback, isAuthenticated: true, hasActiveSubscription: true);

    await coordinator.CyclePlaybackRateAsync(); // 1.0 -> 1.25
    Assert.Equal(1.25, playback.State.PlaybackRate);

    await coordinator.CyclePlaybackRateAsync(); // 1.25 -> 1.5
    Assert.Equal(1.5, playback.State.PlaybackRate);

    await coordinator.CyclePlaybackRateAsync(); // 1.5 -> 0.75
    Assert.Equal(0.75, playback.State.PlaybackRate);
  }

  private static async Task<AudioPlayerCoordinator> CreateCoordinatorAsync(
    FakeAudioApiClient api,
    FakeAudioPlaybackService playback,
    bool isAuthenticated,
    bool hasActiveSubscription)
  {
    var config = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = "https://api.liturg.test" })
      .Build();

    var sessionStore = new InMemorySessionStore(isAuthenticated ? "jwt-token" : null);
    var subHandler = new StubHttpHandler(req =>
    {
      if (req.RequestUri?.AbsolutePath.Contains("/assinaturas/atual", StringComparison.OrdinalIgnoreCase) == true)
      {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
          Content = new StringContent(
            $$"""{"hasActiveAccess":{{(hasActiveSubscription ? "true" : "false")}},"status":"{{(hasActiveSubscription ? "Active" : "None")}}"}""",
            Encoding.UTF8,
            "application/json")
        };
      }

      return new HttpResponseMessage(HttpStatusCode.NotFound);
    });
    var http = new HttpClient(subHandler) { BaseAddress = new Uri("https://api.liturg.test/") };

    var accountApi = new AccountApiClient(http, config, sessionStore);
    var accountSync = new AccountSyncService(
      sessionStore,
      accountApi,
      new NullFavoritesStore(),
      new NullPrefsStore(),
      new NullRosaryCompletionsStore(),
      new NullActivitiesStore());
    var accountSession = new AccountSessionService(sessionStore, accountApi, accountSync, new NullExternalAuth());
    await accountSession.InitializeAsync();

    var subsApi = new SubscriptionsApiClient(http, config, sessionStore);
    var subscriptionState = new SubscriptionStateService(accountSession, subsApi, new NullPurchaseClient());
    if (isAuthenticated)
    {
      await subscriptionState.RefreshAsync(CancellationToken.None);
    }

    return new AudioPlayerCoordinator(api, playback, accountSession, subscriptionState);
  }

  private sealed class FakeAudioApiClient : IAudioApiClient
  {
    private int _urlCounter;
    public int SampleCalls { get; private set; }
    public int LiturgyCalls { get; private set; }
    public int ChapterCalls { get; private set; }
    public int DayPlaylistCalls { get; private set; }
    public Error? NextChapterFailure { get; set; }

    public Task<Result<FreeVoiceSampleJson>> GetFreeSampleAsync(CancellationToken ct = default)
    {
      SampleCalls++;
      return Task.FromResult(Result.Success(new FreeVoiceSampleJson(
        Guid.NewGuid(),
        "Amostra LITURG",
        $"https://media.liturg.test/sample-{++_urlCounter}.mp3",
        DateTimeOffset.UtcNow.AddMinutes(15),
        15,
        120_000,
        "audio/mpeg")));
    }

    public Task<Result<LiturgyWordAudioPlaylistJson>> GetLiturgyWordPlaylistAsync(DateOnly date, CancellationToken ct = default)
    {
      LiturgyCalls++;
      var exp = DateTimeOffset.UtcNow.AddMinutes(15);
      return Task.FromResult(Result.Success(new LiturgyWordAudioPlaylistJson(
        date.ToString("yyyy-MM-dd"),
        "Oitava do Natal",
        [
          new AudioTrackJson(Guid.NewGuid(), $"liturgy:{date:yyyy-MM-dd}:first-reading", "FirstReading", "Primeira Leitura", $"https://media.liturg.test/l1-{++_urlCounter}.mp3", exp, 90, 720_000, "audio/mpeg", true),
          new AudioTrackJson(Guid.NewGuid(), $"liturgy:{date:yyyy-MM-dd}:psalm", "Psalm", "Salmo Responsorial", $"https://media.liturg.test/l2-{++_urlCounter}.mp3", exp, 65, 520_000, "audio/mpeg", true),
          new AudioTrackJson(Guid.NewGuid(), $"liturgy:{date:yyyy-MM-dd}:gospel", "Gospel", "Evangelho", $"https://media.liturg.test/l3-{++_urlCounter}.mp3", exp, 110, 880_000, "audio/mpeg", true)
        ])));
    }

    public Task<Result<AudioTrackJson>> GetBibleChapterAsync(int canonicalIndex, CancellationToken ct = default)
    {
      ChapterCalls++;
      if (NextChapterFailure is { } err)
      {
        return Task.FromResult(Result.Failure<AudioTrackJson>(err));
      }

      return Task.FromResult(Result.Success(new AudioTrackJson(
        Guid.NewGuid(),
        $"bible:chapter:{canonicalIndex}",
        $"chapter-{canonicalIndex}",
        $"Gênesis {canonicalIndex}",
        $"https://media.liturg.test/ch-{canonicalIndex}-{++_urlCounter}.mp3",
        DateTimeOffset.UtcNow.AddMinutes(15),
        180,
        1_400_000,
        "audio/mpeg",
        true)));
    }

    public Task<Result<BibleDayAudioPlaylistJson>> GetBibleDayPlaylistAsync(int dayNumber, CancellationToken ct = default)
    {
      DayPlaylistCalls++;
      return Task.FromResult(Result.Success(new BibleDayAudioPlaylistJson(
        dayNumber,
        new DateOnly(2026, 12, 30),
        [
          new AudioTrackJson(Guid.NewGuid(), "bible:chapter:1", "chapter-1", "Gênesis 1", $"https://media.liturg.test/d-{++_urlCounter}.mp3", DateTimeOffset.UtcNow.AddMinutes(15), 180, 1_400_000, "audio/mpeg", true)
        ])));
    }
  }

  private sealed class FakeAudioPlaybackService : IAudioPlaybackService
  {
    public AudioPlayerState State { get; private set; } = AudioPlayerState.Empty;
    public bool SupportsOfflineDownload => false;
    public event Action? StateChanged;
    public event Func<AudioTrackItem, CancellationToken, Task<Result<AudioTrackItem>>>? TrackUrlRefreshRequested;

    public Task LoadPlaylistAsync(IReadOnlyList<AudioTrackItem> tracks, int startIndex = 0, bool isSampleMode = false, bool autoPlay = true, CancellationToken ct = default)
    {
      State = State with
      {
        Playlist = tracks,
        CurrentTrackIndex = startIndex,
        IsPlaying = autoPlay,
        IsSampleMode = isSampleMode,
        DurationSeconds = tracks[startIndex].DurationSeconds ?? 0,
        PositionSeconds = 0
      };
      StateChanged?.Invoke();
      return Task.CompletedTask;
    }

    public Task PlayAsync(CancellationToken ct = default)
    {
      State = State with { IsPlaying = true };
      StateChanged?.Invoke();
      return Task.CompletedTask;
    }

    public Task PauseAsync(CancellationToken ct = default)
    {
      State = State with { IsPlaying = false };
      StateChanged?.Invoke();
      return Task.CompletedTask;
    }

    public Task SeekAsync(double positionSeconds, CancellationToken ct = default)
    {
      State = State with { PositionSeconds = positionSeconds };
      StateChanged?.Invoke();
      return Task.CompletedTask;
    }

    public Task SkipRelativeAsync(double deltaSeconds, CancellationToken ct = default) =>
      SeekAsync(Math.Max(0, State.PositionSeconds + deltaSeconds), ct);

    public Task NextTrackAsync(CancellationToken ct = default) => Task.CompletedTask;
    public Task PreviousTrackAsync(CancellationToken ct = default) => Task.CompletedTask;

    public Task SetPlaybackRateAsync(double rate, CancellationToken ct = default)
    {
      State = State with { PlaybackRate = rate };
      StateChanged?.Invoke();
      return Task.CompletedTask;
    }

    public Task StopAndClearAsync(CancellationToken ct = default)
    {
      State = AudioPlayerState.Empty;
      StateChanged?.Invoke();
      return Task.CompletedTask;
    }

    public Task<Result<AudioTrackItem>> SimulateTrackUrlRefreshAsync(AudioTrackItem? track = null) =>
      TrackUrlRefreshRequested!.Invoke(track ?? State.CurrentTrack!, CancellationToken.None);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
  }

  private sealed class StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
      Task.FromResult(responder(request));
  }

  private sealed class InMemorySessionStore(string? token) : IAccountSessionStore
  {
    public string? Email => IsAuthenticated ? "fiel@liturg.app" : null;
    public string? DisplayName => IsAuthenticated ? "Fiel" : null;
    public string? AccessToken => token;
    public string? RefreshToken => null;
    public bool IsAuthenticated => !string.IsNullOrWhiteSpace(token);
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveSessionAsync(string accessToken, string refreshToken, string email, string displayName) => Task.CompletedTask;
    public Task ClearAsync() => Task.CompletedTask;
    public Task UpdateAccessAsync(string accessToken, string refreshToken) => Task.CompletedTask;
  }

  private sealed class NullPrefsStore : IUserPreferencesStore
  {
    public decimal ReadingScale => 1.0m;
    public Liturg.UI.Razor.Theme.LiturgAppearance Appearance => Liturg.UI.Razor.Theme.LiturgAppearance.Sistema;
    public bool HapticsEnabled => true;
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveAsync(decimal scale, Liturg.UI.Razor.Theme.LiturgAppearance appearance, bool hapticsEnabled) => Task.CompletedTask;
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

  private sealed class NullRosaryCompletionsStore : IRosaryCompletionStore
  {
    public long Version => 0;
    public IReadOnlyList<LocalRosaryCompletion> Entries => [];
    public Task LoadAsync() => Task.CompletedTask;
    public Task AddAsync(LocalRosaryCompletion item) => Task.CompletedTask;
    public Task MergeRemoteAsync(long version, IReadOnlyList<LocalRosaryCompletion> remoteEntries) => Task.CompletedTask;
  }

  private sealed class NullActivitiesStore : IDevotionalActivityStore
  {
    public long Version => 0;
    public IReadOnlyList<LocalDevotionalActivity> Entries => [];
    public Task LoadAsync() => Task.CompletedTask;
    public Task AddAsync(LocalDevotionalActivity item) => Task.CompletedTask;
    public Task MergeRemoteAsync(long version, IReadOnlyList<LocalDevotionalActivity> remoteEntries) => Task.CompletedTask;
  }

  private sealed class NullExternalAuth : IExternalAuthProviderClient
  {
    public Task<Result<string>> AcquireIdTokenAsync(string provider, string clientId, CancellationToken ct) =>
      Task.FromResult(Result.Failure<string>(new Error("ext.unsupported", "Não suportado", ErrorType.Validation)));
  }

  private sealed class NullPurchaseClient : ISubscriptionPurchaseClient
  {
    public bool IsSupported => false;
    public bool UsesServerPlanCatalog => false;
    public Task<Result<SubscriptionPurchaseOutcome>> StartSubscriptionAsync(string? planCode, string? returnPath, CancellationToken ct) =>
      Task.FromResult(Result.Failure<SubscriptionPurchaseOutcome>(new Error("sub.unsupported", "Não suportado", ErrorType.Validation)));
    public Task<Result<SubscriptionPurchaseOutcome>> RestoreSubscriptionAsync(CancellationToken ct) =>
      Task.FromResult(Result.Failure<SubscriptionPurchaseOutcome>(new Error("sub.unsupported", "Não suportado", ErrorType.Validation)));
  }
}
