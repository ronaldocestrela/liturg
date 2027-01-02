using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Audio;

/// <summary>
/// Testes unitários para <see cref="NativeAudioPlaybackService"/> (playlist, comandos remotos de tela bloqueada,
/// velocidade, salto ±15s e diferenciação entre Presigned URL remota e arquivo local offline).
/// </summary>
public sealed class NativeAudioPlaybackServiceTests
{
  [Fact]
  public async Task SupportsOfflineDownload_e_verdadeiro_e_avanca_playlist_ao_terminar_faixa()
  {
    var platform = new FakeNativePlatformPlayer();
    await using var service = new NativeAudioPlaybackService(platform);

    Assert.True(service.SupportsOfflineDownload);

    var tracks = new[]
    {
      CreateTrack("liturgy:2026-12-30:first", "FirstReading", "Primeira Leitura", isLocalFile: true),
      CreateTrack("liturgy:2026-12-30:gospel", "Gospel", "Evangelho", isLocalFile: true)
    };

    await service.LoadPlaylistAsync(tracks, startIndex: 0, isSampleMode: false, autoPlay: true);
    Assert.Equal(0, service.State.CurrentTrackIndex);
    Assert.Single(platform.LoadedSources);
    Assert.True(platform.LoadedSources[0].IsLocalFile);

    platform.RaiseTrackEnded();
    await Task.Delay(20);

    Assert.Equal(1, service.State.CurrentTrackIndex);
    Assert.Equal(2, platform.LoadedSources.Count);
    Assert.Equal("Evangelho", platform.LoadedSources[1].Title);
  }

  [Fact]
  public async Task PlayAsync_nao_tenta_renovar_url_para_arquivo_local_mesmo_com_expires_passado()
  {
    var platform = new FakeNativePlatformPlayer();
    await using var service = new NativeAudioPlaybackService(platform);

    var refreshCalls = 0;
    service.TrackUrlRefreshRequested += (track, _) =>
    {
      refreshCalls++;
      return Task.FromResult(Result.Success(track));
    };

    var localTrack = new AudioTrackItem(
      Guid.NewGuid(),
      "bible:chapter:1",
      "chapter-1",
      "Gênesis 1",
      "Desafio Bíblico",
      "/tmp/audio_cache/abc.mp3",
      DateTimeOffset.UtcNow.AddHours(-2),
      180,
      IsLocalFile: true);

    await service.LoadPlaylistAsync([localTrack], autoPlay: false);
    await service.PlayAsync();

    Assert.Equal(0, refreshCalls);
    Assert.Equal(1, platform.PlayCalls);
  }

  [Fact]
  public async Task PlayAsync_renova_presigned_url_quando_remota_esta_expirada()
  {
    var platform = new FakeNativePlatformPlayer();
    await using var service = new NativeAudioPlaybackService(platform);

    var refreshCalls = 0;
    service.TrackUrlRefreshRequested += (track, _) =>
    {
      refreshCalls++;
      return Task.FromResult(Result.Success(track with
      {
        AudioUrl = "https://media.liturg.app/renewed.mp3",
        ExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(15)
      }));
    };

    var expiredRemote = new AudioTrackItem(
      Guid.NewGuid(),
      "bible:chapter:1",
      "chapter-1",
      "Gênesis 1",
      "Desafio Bíblico",
      "https://media.liturg.app/expired.mp3",
      DateTimeOffset.UtcNow.AddMinutes(-1),
      180,
      IsLocalFile: false);

    await service.LoadPlaylistAsync([expiredRemote], autoPlay: true);

    Assert.Equal(1, refreshCalls);
    Assert.Equal("https://media.liturg.app/renewed.mp3", platform.LoadedSources[0].UriOrPath);
  }

  [Fact]
  public async Task Comandos_remotos_de_tela_bloqueada_controlam_skip_velocidade_e_faixas()
  {
    var platform = new FakeNativePlatformPlayer();
    await using var service = new NativeAudioPlaybackService(platform);

    var tracks = new[]
    {
      CreateTrack("bible:chapter:1", "chapter-1", "Gênesis 1", isLocalFile: true),
      CreateTrack("bible:chapter:2", "chapter-2", "Gênesis 2", isLocalFile: true)
    };

    await service.LoadPlaylistAsync(tracks, autoPlay: true);
    platform.RaiseDuration(120);
    platform.RaisePosition(30);

    platform.RaiseRemoteCommand(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.SkipForward15));
    await Task.Delay(20);
    Assert.Equal(45, service.State.PositionSeconds);

    platform.RaiseRemoteCommand(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.SkipBackward15));
    await Task.Delay(20);
    Assert.Equal(30, service.State.PositionSeconds);

    await service.SetPlaybackRateAsync(1.25);
    Assert.Equal(1.25, service.State.PlaybackRate);
    Assert.Equal(1.25, platform.LastPlaybackRate);

    platform.RaiseRemoteCommand(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.Next));
    await Task.Delay(20);
    Assert.Equal(1, service.State.CurrentTrackIndex);
  }

  private static AudioTrackItem CreateTrack(string key, string sectionKey, string title, bool isLocalFile) =>
    new(
      Guid.NewGuid(),
      key,
      sectionKey,
      title,
      "Subtítulo",
      isLocalFile ? $"/private/{sectionKey}.mp3" : $"https://media.liturg.app/{sectionKey}.mp3",
      DateTimeOffset.UtcNow.AddMinutes(15),
      120,
      isLocalFile);

  private sealed class FakeNativePlatformPlayer : INativeAudioPlatformPlayer
  {
    public List<NativeAudioSource> LoadedSources { get; } = [];
    public int PlayCalls { get; private set; }
    public double LastPlaybackRate { get; private set; } = 1.0;

    public event Action<double>? PositionChanged;
    public event Action<double>? DurationChanged;
    public event Action<bool, bool>? PlayStateChanged;
    public event Action? TrackEnded;
    public event Action<string>? PlaybackError { add { } remove { } }
    public event Action<NativeMediaRemoteCommand>? RemoteCommandReceived;

    public Task LoadAsync(NativeAudioSource source, double playbackRate, bool autoPlay, double startPositionSeconds, CancellationToken ct = default)
    {
      LoadedSources.Add(source);
      LastPlaybackRate = playbackRate;
      PlayStateChanged?.Invoke(autoPlay, false);
      return Task.CompletedTask;
    }

    public Task PlayAsync(CancellationToken ct = default)
    {
      PlayCalls++;
      PlayStateChanged?.Invoke(true, false);
      return Task.CompletedTask;
    }

    public Task PauseAsync(CancellationToken ct = default)
    {
      PlayStateChanged?.Invoke(false, false);
      return Task.CompletedTask;
    }

    public Task SeekAsync(double positionSeconds, CancellationToken ct = default)
    {
      PositionChanged?.Invoke(positionSeconds);
      return Task.CompletedTask;
    }

    public Task SetPlaybackRateAsync(double rate, CancellationToken ct = default)
    {
      LastPlaybackRate = rate;
      return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct = default)
    {
      PlayStateChanged?.Invoke(false, false);
      return Task.CompletedTask;
    }

    public void RaisePosition(double seconds) => PositionChanged?.Invoke(seconds);
    public void RaiseDuration(double seconds) => DurationChanged?.Invoke(seconds);
    public void RaiseTrackEnded() => TrackEnded?.Invoke();
    public void RaiseRemoteCommand(NativeMediaRemoteCommand cmd) => RemoteCommandReceived?.Invoke(cmd);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
  }
}
