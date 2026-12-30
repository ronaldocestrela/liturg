#if IOS || MACCATALYST
using AVFoundation;
using CoreMedia;
using Foundation;
using Liturg.Client.Shared.Abstractions;
using MediaPlayer;

namespace Liturg.Mobile.Platforms.iOS.Audio;

/// <summary>
/// Adaptador nativo de reprodução de áudio no iOS/MacCatalyst sobre <see cref="AVPlayer"/>,
/// <see cref="AVAudioSession"/> (<c>AVAudioSessionCategory.Playback</c>), <see cref="MPNowPlayingInfoCenter"/>
/// e <see cref="MPRemoteCommandCenter"/> para reprodução em segundo plano e controles na tela bloqueada (ADR-0057).
/// </summary>
public sealed class IosNativeAudioPlayer : INativeAudioPlatformPlayer
{
  private AVPlayer? _player;
  private NSObject? _timeObserver;
  private NSObject? _didPlayToEndObserver;
  private NativeAudioSource? _currentSource;
  private double _playbackRate = 1.0;
  private bool _remoteCommandsRegistered;

  /// <summary>
  /// Inicializa o player nativo iOS configurando a sessão de áudio em modo Playback.
  /// </summary>
  public IosNativeAudioPlayer()
  {
    ConfigureAudioSession();
    RegisterRemoteCommands();
  }

  /// <inheritdoc />
  public event Action<double>? PositionChanged;

  /// <inheritdoc />
  public event Action<double>? DurationChanged;

  /// <inheritdoc />
  public event Action<bool, bool>? PlayStateChanged;

  /// <inheritdoc />
  public event Action? TrackEnded;

  /// <inheritdoc />
  public event Action<string>? PlaybackError;

  /// <inheritdoc />
  public event Action<NativeMediaRemoteCommand>? RemoteCommandReceived;

  /// <inheritdoc />
  public async Task LoadAsync(
    NativeAudioSource source,
    double playbackRate,
    bool autoPlay,
    double startPositionSeconds,
    CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(source);

    _currentSource = source;
    _playbackRate = playbackRate;
    CleanupCurrentPlayer();
    ConfigureAudioSession();

    var url = source.IsLocalFile
      ? NSUrl.FromFilename(source.UriOrPath)
      : NSUrl.FromString(source.UriOrPath);

    if (url is null)
    {
      PlaybackError?.Invoke("Endereço de áudio inválido.");
      return;
    }

    var item = new AVPlayerItem(url);
    _player = new AVPlayer(item);

    _didPlayToEndObserver = AVPlayerItem.Notifications.ObserveDidPlayToEndTime((_, args) =>
    {
      if (ReferenceEquals(args.Notification.Object, item))
      {
        PlayStateChanged?.Invoke(false, false);
        TrackEnded?.Invoke();
      }
    });

    _timeObserver = _player.AddPeriodicTimeObserver(CMTime.FromSeconds(0.5, 600), null, time =>
    {
      if (time.Seconds >= 0 && !double.IsNaN(time.Seconds))
      {
        PositionChanged?.Invoke(time.Seconds);
      }

      var dur = item.Duration.Seconds;
      if (dur > 0 && !double.IsNaN(dur) && !double.IsInfinity(dur))
      {
        DurationChanged?.Invoke(dur);
      }
    });

    if (startPositionSeconds > 0)
    {
      await _player.SeekAsync(CMTime.FromSeconds(startPositionSeconds, 600));
    }

    if (autoPlay)
    {
      await PlayAsync(ct);
    }
    else
    {
      PlayStateChanged?.Invoke(false, false);
      UpdateNowPlayingInfo(isPlaying: false);
    }
  }

  /// <inheritdoc />
  public Task PlayAsync(CancellationToken ct = default)
  {
    if (_player is null)
    {
      return Task.CompletedTask;
    }

    ConfigureAudioSession();
    _player.PlayImmediatelyAtRate((float)_playbackRate);
    PlayStateChanged?.Invoke(true, false);
    UpdateNowPlayingInfo(isPlaying: true);
    return Task.CompletedTask;
  }

  /// <inheritdoc />
  public Task PauseAsync(CancellationToken ct = default)
  {
    _player?.Pause();
    PlayStateChanged?.Invoke(false, false);
    UpdateNowPlayingInfo(isPlaying: false);
    return Task.CompletedTask;
  }

  /// <inheritdoc />
  public async Task SeekAsync(double positionSeconds, CancellationToken ct = default)
  {
    if (_player is null)
    {
      return;
    }

    await _player.SeekAsync(CMTime.FromSeconds(Math.Max(0, positionSeconds), 600));
    PositionChanged?.Invoke(positionSeconds);
    UpdateNowPlayingInfo(isPlaying: _player.Rate > 0);
  }

  /// <inheritdoc />
  public Task SetPlaybackRateAsync(double rate, CancellationToken ct = default)
  {
    _playbackRate = rate;
    if (_player is not null && _player.Rate > 0)
    {
      _player.Rate = (float)rate;
      UpdateNowPlayingInfo(isPlaying: true);
    }

    return Task.CompletedTask;
  }

  /// <inheritdoc />
  public Task StopAsync(CancellationToken ct = default)
  {
    CleanupCurrentPlayer();
    MPNowPlayingInfoCenter.DefaultCenter.NowPlaying = null;
    PlayStateChanged?.Invoke(false, false);
    return Task.CompletedTask;
  }

  private static void ConfigureAudioSession()
  {
    try
    {
      var session = AVAudioSession.SharedInstance();
      session.SetCategory(AVAudioSessionCategory.Playback);
      session.SetActive(true);
    }
    catch
    {
      // Melhor esforço caso o simulador não possua saída de áudio ativa.
    }
  }

  private void RegisterRemoteCommands()
  {
    if (_remoteCommandsRegistered)
    {
      return;
    }

    var center = MPRemoteCommandCenter.Shared;
    center.PlayCommand.Enabled = true;
    center.PlayCommand.AddTarget(_ =>
    {
      RemoteCommandReceived?.Invoke(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.Play));
      return MPRemoteCommandHandlerStatus.Success;
    });

    center.PauseCommand.Enabled = true;
    center.PauseCommand.AddTarget(_ =>
    {
      RemoteCommandReceived?.Invoke(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.Pause));
      return MPRemoteCommandHandlerStatus.Success;
    });

    center.TogglePlayPauseCommand.Enabled = true;
    center.TogglePlayPauseCommand.AddTarget(_ =>
    {
      RemoteCommandReceived?.Invoke(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.TogglePlayPause));
      return MPRemoteCommandHandlerStatus.Success;
    });

    center.NextTrackCommand.Enabled = true;
    center.NextTrackCommand.AddTarget(_ =>
    {
      RemoteCommandReceived?.Invoke(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.Next));
      return MPRemoteCommandHandlerStatus.Success;
    });

    center.PreviousTrackCommand.Enabled = true;
    center.PreviousTrackCommand.AddTarget(_ =>
    {
      RemoteCommandReceived?.Invoke(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.Previous));
      return MPRemoteCommandHandlerStatus.Success;
    });

    center.SkipForwardCommand.Enabled = true;
    center.SkipForwardCommand.PreferredIntervals = [15];
    center.SkipForwardCommand.AddTarget(_ =>
    {
      RemoteCommandReceived?.Invoke(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.SkipForward15));
      return MPRemoteCommandHandlerStatus.Success;
    });

    center.SkipBackwardCommand.Enabled = true;
    center.SkipBackwardCommand.PreferredIntervals = [15];
    center.SkipBackwardCommand.AddTarget(_ =>
    {
      RemoteCommandReceived?.Invoke(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.SkipBackward15));
      return MPRemoteCommandHandlerStatus.Success;
    });

    center.ChangePlaybackPositionCommand.Enabled = true;
    center.ChangePlaybackPositionCommand.AddTarget(e =>
    {
      if (e is MPChangePlaybackPositionCommandEvent posEvent)
      {
        RemoteCommandReceived?.Invoke(new NativeMediaRemoteCommand(
          NativeMediaRemoteCommandKind.SeekTo,
          posEvent.PositionTime));
        return MPRemoteCommandHandlerStatus.Success;
      }

      return MPRemoteCommandHandlerStatus.CommandFailed;
    });

    _remoteCommandsRegistered = true;
  }

  private void UpdateNowPlayingInfo(bool isPlaying)
  {
    if (_currentSource is null)
    {
      return;
    }

    var currentSeconds = _player?.CurrentTime.Seconds ?? 0;
    var durationSeconds = _player?.CurrentItem?.Duration.Seconds ?? _currentSource.DurationSeconds;
    if (double.IsNaN(durationSeconds) || double.IsInfinity(durationSeconds) || durationSeconds <= 0)
    {
      durationSeconds = _currentSource.DurationSeconds;
    }

    MPNowPlayingInfoCenter.DefaultCenter.NowPlaying = new MPNowPlayingInfo
    {
      Title = _currentSource.Title,
      Artist = "LITURG",
      AlbumTitle = _currentSource.Subtitle,
      PlaybackDuration = durationSeconds,
      ElapsedPlaybackTime = double.IsNaN(currentSeconds) ? 0 : currentSeconds,
      PlaybackRate = isPlaying ? _playbackRate : 0.0
    };
  }

  private void CleanupCurrentPlayer()
  {
    if (_player is not null && _timeObserver is not null)
    {
      _player.RemoveTimeObserver(_timeObserver);
      _timeObserver.Dispose();
      _timeObserver = null;
    }

    _didPlayToEndObserver?.Dispose();
    _didPlayToEndObserver = null;

    _player?.Pause();
    _player?.Dispose();
    _player = null;
  }

  /// <inheritdoc />
  public ValueTask DisposeAsync()
  {
    CleanupCurrentPlayer();
    return ValueTask.CompletedTask;
  }
}
#endif
