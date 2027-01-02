using Liturg.Client.Shared.Abstractions;
using Liturg.SharedKernel;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Implementação multiplataforma de <see cref="IAudioPlaybackService"/> para o cliente Mobile (.NET MAUI),
/// coordenando fila de playlist, velocidade, ±15s, renovação de Presigned URLs remotas, reprodução transparente
/// de arquivos locais e comandos remotos de tela bloqueada sobre <see cref="INativeAudioPlatformPlayer"/> (ADR-0057).
/// </summary>
public sealed class NativeAudioPlaybackService : IAudioPlaybackService
{
  private static readonly TimeSpan ExpirySafetyMargin = TimeSpan.FromSeconds(30);
  private readonly INativeAudioPlatformPlayer _platformPlayer;
  private readonly TimeProvider _timeProvider;
  private bool _retriedExpiredErrorForCurrentTrack;

  /// <summary>
  /// Inicializa o serviço de reprodução nativo com o adaptador de plataforma informado.
  /// </summary>
  /// <param name="platformPlayer">Motor de mídia nativo (Android MediaPlayer/MediaSession ou iOS AVPlayer).</param>
  /// <param name="timeProvider">Provedor de relógio UTC opcional para verificação de expiração de Presigned URLs.</param>
  public NativeAudioPlaybackService(
    INativeAudioPlatformPlayer platformPlayer,
    TimeProvider? timeProvider = null)
  {
    _platformPlayer = platformPlayer ?? throw new ArgumentNullException(nameof(platformPlayer));
    _timeProvider = timeProvider ?? TimeProvider.System;

    _platformPlayer.PositionChanged += OnPositionChanged;
    _platformPlayer.DurationChanged += OnDurationChanged;
    _platformPlayer.PlayStateChanged += OnPlayStateChanged;
    _platformPlayer.TrackEnded += OnTrackEnded;
    _platformPlayer.PlaybackError += OnPlaybackError;
    _platformPlayer.RemoteCommandReceived += OnRemoteCommandReceived;
  }

  /// <inheritdoc />
  public AudioPlayerState State { get; private set; } = AudioPlayerState.Empty;

  /// <inheritdoc />
  public bool SupportsOfflineDownload => true;

  /// <inheritdoc />
  public event Action? StateChanged;

  /// <inheritdoc />
  public event Func<AudioTrackItem, CancellationToken, Task<Result<AudioTrackItem>>>? TrackUrlRefreshRequested;

  /// <inheritdoc />
  public async Task LoadPlaylistAsync(
    IReadOnlyList<AudioTrackItem> tracks,
    int startIndex = 0,
    bool isSampleMode = false,
    bool autoPlay = true,
    CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(tracks);

    if (tracks.Count == 0)
    {
      await StopAndClearAsync(ct);
      return;
    }

    var safeIndex = Math.Clamp(startIndex, 0, tracks.Count - 1);
    var copy = tracks.ToArray();
    var target = copy[safeIndex];

    State = State with
    {
      Playlist = copy,
      CurrentTrackIndex = safeIndex,
      IsPlaying = false,
      IsBuffering = autoPlay,
      PositionSeconds = 0,
      DurationSeconds = target.DurationSeconds ?? 0,
      IsSampleMode = isSampleMode,
      ErrorMessage = null
    };
    _retriedExpiredErrorForCurrentTrack = false;
    NotifyChanged();

    await LoadCurrentTrackInternalAsync(startPositionSeconds: 0, autoPlay, ct);
  }

  /// <inheritdoc />
  public async Task PlayAsync(CancellationToken ct = default)
  {
    if (!State.HasActivePlaylist || State.CurrentTrack is not { } current)
    {
      return;
    }

    if (!current.IsLocalFile && IsUrlExpiredOrNearExpiry(current))
    {
      var refreshed = await TryRefreshCurrentTrackAsync(ct);
      if (!refreshed)
      {
        return;
      }

      await LoadCurrentTrackInternalAsync(State.PositionSeconds, autoPlay: true, ct);
      return;
    }

    State = State with { IsBuffering = !current.IsLocalFile, ErrorMessage = null };
    NotifyChanged();
    await _platformPlayer.PlayAsync(ct);
  }

  /// <inheritdoc />
  public async Task PauseAsync(CancellationToken ct = default)
  {
    if (!State.HasActivePlaylist)
    {
      return;
    }

    await _platformPlayer.PauseAsync(ct);
    State = State with { IsPlaying = false, IsBuffering = false };
    NotifyChanged();
  }

  /// <inheritdoc />
  public async Task SeekAsync(double positionSeconds, CancellationToken ct = default)
  {
    if (!State.HasActivePlaylist)
    {
      return;
    }

    var clamped = State.DurationSeconds > 0
      ? Math.Clamp(positionSeconds, 0, State.DurationSeconds)
      : Math.Max(0, positionSeconds);

    State = State with { PositionSeconds = clamped };
    NotifyChanged();
    await _platformPlayer.SeekAsync(clamped, ct);
  }

  /// <inheritdoc />
  public Task SkipRelativeAsync(double deltaSeconds, CancellationToken ct = default) =>
    SeekAsync(State.PositionSeconds + deltaSeconds, ct);

  /// <inheritdoc />
  public async Task NextTrackAsync(CancellationToken ct = default)
  {
    if (!State.CanGoNext)
    {
      return;
    }

    var nextIndex = State.CurrentTrackIndex + 1;
    var nextTrack = State.Playlist[nextIndex];
    State = State with
    {
      CurrentTrackIndex = nextIndex,
      IsPlaying = false,
      IsBuffering = !nextTrack.IsLocalFile,
      PositionSeconds = 0,
      DurationSeconds = nextTrack.DurationSeconds ?? 0,
      ErrorMessage = null
    };
    _retriedExpiredErrorForCurrentTrack = false;
    NotifyChanged();

    await LoadCurrentTrackInternalAsync(startPositionSeconds: 0, autoPlay: true, ct);
  }

  /// <inheritdoc />
  public async Task PreviousTrackAsync(CancellationToken ct = default)
  {
    if (!State.HasActivePlaylist)
    {
      return;
    }

    if (State.PositionSeconds > 3.0 || !State.CanGoPrevious)
    {
      await SeekAsync(0, ct);
      return;
    }

    var prevIndex = State.CurrentTrackIndex - 1;
    var prevTrack = State.Playlist[prevIndex];
    State = State with
    {
      CurrentTrackIndex = prevIndex,
      IsPlaying = false,
      IsBuffering = !prevTrack.IsLocalFile,
      PositionSeconds = 0,
      DurationSeconds = prevTrack.DurationSeconds ?? 0,
      ErrorMessage = null
    };
    _retriedExpiredErrorForCurrentTrack = false;
    NotifyChanged();

    await LoadCurrentTrackInternalAsync(startPositionSeconds: 0, autoPlay: true, ct);
  }

  /// <inheritdoc />
  public async Task SetPlaybackRateAsync(double rate, CancellationToken ct = default)
  {
    var normalized = AudioPlayerState.SupportedRates.Contains(rate) ? rate : 1.0;
    State = State with { PlaybackRate = normalized };
    NotifyChanged();
    await _platformPlayer.SetPlaybackRateAsync(normalized, ct);
  }

  /// <inheritdoc />
  public async Task StopAndClearAsync(CancellationToken ct = default)
  {
    await _platformPlayer.StopAsync(ct);
    State = AudioPlayerState.Empty with { PlaybackRate = State.PlaybackRate };
    _retriedExpiredErrorForCurrentTrack = false;
    NotifyChanged();
  }

  private async Task LoadCurrentTrackInternalAsync(double startPositionSeconds, bool autoPlay, CancellationToken ct)
  {
    if (State.CurrentTrack is not { } current)
    {
      return;
    }

    if (!current.IsLocalFile && IsUrlExpiredOrNearExpiry(current))
    {
      var refreshed = await TryRefreshCurrentTrackAsync(ct);
      if (!refreshed)
      {
        return;
      }

      current = State.CurrentTrack!;
    }

    var source = new NativeAudioSource(
      UriOrPath: current.AudioUrl,
      IsLocalFile: current.IsLocalFile,
      Title: current.Title,
      Subtitle: current.Subtitle ?? "LITURG",
      DurationSeconds: current.DurationSeconds ?? 0,
      CanGoPrevious: !State.IsSampleMode && State.CanGoPrevious,
      CanGoNext: !State.IsSampleMode && State.CanGoNext);

    await _platformPlayer.LoadAsync(source, State.PlaybackRate, autoPlay, startPositionSeconds, ct);
  }

  private bool IsUrlExpiredOrNearExpiry(AudioTrackItem track) =>
    string.IsNullOrWhiteSpace(track.AudioUrl)
    || track.ExpiresAtUtc <= _timeProvider.GetUtcNow().Add(ExpirySafetyMargin);

  private async Task<bool> TryRefreshCurrentTrackAsync(CancellationToken ct)
  {
    if (TrackUrlRefreshRequested is null || State.CurrentTrack is not { } current || current.IsLocalFile)
    {
      return false;
    }

    State = State with { IsBuffering = true, ErrorMessage = null };
    NotifyChanged();

    var refreshResult = await TrackUrlRefreshRequested.Invoke(current, ct);
    if (refreshResult.IsFailure)
    {
      State = State with
      {
        IsPlaying = false,
        IsBuffering = false,
        ErrorMessage = refreshResult.Error.Message
      };
      NotifyChanged();
      return false;
    }

    var updatedPlaylist = State.Playlist.ToArray();
    updatedPlaylist[State.CurrentTrackIndex] = refreshResult.Value;
    State = State with { Playlist = updatedPlaylist };
    NotifyChanged();
    return true;
  }

  private void OnPositionChanged(double seconds)
  {
    if (!State.HasActivePlaylist)
    {
      return;
    }

    State = State with { PositionSeconds = Math.Max(0, seconds) };
    NotifyChanged();
  }

  private void OnDurationChanged(double durationSeconds)
  {
    if (!State.HasActivePlaylist || durationSeconds <= 0)
    {
      return;
    }

    State = State with { DurationSeconds = durationSeconds };
    NotifyChanged();
  }

  private void OnPlayStateChanged(bool isPlaying, bool isBuffering)
  {
    if (!State.HasActivePlaylist)
    {
      return;
    }

    State = State with { IsPlaying = isPlaying, IsBuffering = isBuffering };
    NotifyChanged();
  }

  private async void OnTrackEnded()
  {
    if (!State.HasActivePlaylist)
    {
      return;
    }

    if (!State.IsSampleMode && State.CanGoNext)
    {
      await NextTrackAsync();
      return;
    }

    State = State with
    {
      IsPlaying = false,
      IsBuffering = false,
      PositionSeconds = State.DurationSeconds
    };
    NotifyChanged();
  }

  private async void OnPlaybackError(string message)
  {
    if (!State.HasActivePlaylist)
    {
      return;
    }

    var current = State.CurrentTrack;
    if (current is { IsLocalFile: false }
        && !_retriedExpiredErrorForCurrentTrack
        && TrackUrlRefreshRequested is not null)
    {
      _retriedExpiredErrorForCurrentTrack = true;
      var refreshed = await TryRefreshCurrentTrackAsync(CancellationToken.None);
      if (refreshed)
      {
        await LoadCurrentTrackInternalAsync(State.PositionSeconds, autoPlay: true, CancellationToken.None);
        return;
      }
    }

    State = State with
    {
      IsPlaying = false,
      IsBuffering = false,
      ErrorMessage = string.IsNullOrWhiteSpace(message)
        ? "Não foi possível reproduzir o áudio no momento. Verifique sua conexão e tente novamente."
        : message
    };
    NotifyChanged();
  }

  private async void OnRemoteCommandReceived(NativeMediaRemoteCommand command)
  {
    try
    {
      switch (command.Kind)
      {
        case NativeMediaRemoteCommandKind.Play:
          await PlayAsync();
          break;
        case NativeMediaRemoteCommandKind.Pause:
          await PauseAsync();
          break;
        case NativeMediaRemoteCommandKind.TogglePlayPause:
          await (State.IsPlaying ? PauseAsync() : PlayAsync());
          break;
        case NativeMediaRemoteCommandKind.Next:
          await NextTrackAsync();
          break;
        case NativeMediaRemoteCommandKind.Previous:
          await PreviousTrackAsync();
          break;
        case NativeMediaRemoteCommandKind.SkipForward15:
          await SkipRelativeAsync(15);
          break;
        case NativeMediaRemoteCommandKind.SkipBackward15:
          await SkipRelativeAsync(-15);
          break;
        case NativeMediaRemoteCommandKind.SeekTo when command.SeekPositionSeconds.HasValue:
          await SeekAsync(command.SeekPositionSeconds.Value);
          break;
        case NativeMediaRemoteCommandKind.Stop:
          await StopAndClearAsync();
          break;
      }
    }
    catch
    {
      // Protege eventos nativos assíncronos contra exceções não tratadas na thread da plataforma.
    }
  }

  private void NotifyChanged() => StateChanged?.Invoke();

  /// <inheritdoc />
  public async ValueTask DisposeAsync()
  {
    _platformPlayer.PositionChanged -= OnPositionChanged;
    _platformPlayer.DurationChanged -= OnDurationChanged;
    _platformPlayer.PlayStateChanged -= OnPlayStateChanged;
    _platformPlayer.TrackEnded -= OnTrackEnded;
    _platformPlayer.PlaybackError -= OnPlaybackError;
    _platformPlayer.RemoteCommandReceived -= OnRemoteCommandReceived;

    await _platformPlayer.DisposeAsync();
  }
}
