#if ANDROID
using System.Timers;
using Android.Content;
using Android.Media;
using Liturg.Client.Shared.Abstractions;
using AndroidApplication = Android.App.Application;

namespace Liturg.Mobile.Platforms.Android.Audio;

/// <summary>
/// Adaptador nativo de reprodução de áudio no Android sobre <see cref="MediaPlayer"/>,
/// integrado ao <see cref="LiturgAudioForegroundService"/> (MediaSession + notificação persistente)
/// e ao gerenciamento de foco de áudio do sistema (ADR-0057).
/// </summary>
public sealed class AndroidNativeAudioPlayer : Java.Lang.Object, INativeAudioPlatformPlayer, AudioManager.IOnAudioFocusChangeListener
{
  private readonly Context _context;
  private readonly AudioManager? _audioManager;
  private readonly System.Timers.Timer _positionTimer;
  private readonly BecomingNoisyReceiver _noisyReceiver;
  private MediaPlayer? _player;
  private AudioFocusRequestClass? _audioFocusRequest;
  private NativeAudioSource? _currentSource;
  private double _playbackRate = 1.0;
  private double _pendingStartPositionSeconds;
  private bool _pendingAutoPlay;
  private bool _isPrepared;
  private bool _noisyReceiverRegistered;

  /// <summary>
  /// Inicializa o player nativo Android.
  /// </summary>
  public AndroidNativeAudioPlayer()
  {
    _context = AndroidApplication.Context;
    _audioManager = (AudioManager?)_context.GetSystemService(Context.AudioService);
    _positionTimer = new System.Timers.Timer(500) { AutoReset = true };
    _positionTimer.Elapsed += OnPositionTimerElapsed;
    _noisyReceiver = new BecomingNoisyReceiver(() => _ = PauseAsync());

    LiturgAudioForegroundService.RegisterRemoteCommandHandler(cmd => RemoteCommandReceived?.Invoke(cmd));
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
  public Task LoadAsync(
    NativeAudioSource source,
    double playbackRate,
    bool autoPlay,
    double startPositionSeconds,
    CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(source);

    _currentSource = source;
    _playbackRate = playbackRate;
    _pendingAutoPlay = autoPlay;
    _pendingStartPositionSeconds = Math.Max(0, startPositionSeconds);
    _isPrepared = false;

    ReleasePlayerOnly();

    try
    {
      var player = new MediaPlayer();
      var attributes = new AudioAttributes.Builder()!
        .SetUsage(AudioUsageKind.Media)!
        .SetContentType(AudioContentType.Speech)!
        .Build()!;
      player.SetAudioAttributes(attributes);
      player.SetWakeMode(_context, global::Android.OS.WakeLockFlags.Partial);

      player.Prepared += OnPlayerPrepared;
      player.Completion += OnPlayerCompletion;
      player.Error += OnPlayerError;

      player.SetDataSource(source.UriOrPath);
      _player = player;

      PlayStateChanged?.Invoke(false, true);
      player.PrepareAsync();
    }
    catch (Exception)
    {
      PlaybackError?.Invoke("Não foi possível carregar o áudio neste dispositivo.");
    }

    return Task.CompletedTask;
  }

  /// <inheritdoc />
  public Task PlayAsync(CancellationToken ct = default)
  {
    if (_player is null || !_isPrepared)
    {
      return Task.CompletedTask;
    }

    if (!RequestAudioFocus())
    {
      return Task.CompletedTask;
    }

    RegisterNoisyReceiver();
    ApplyPlaybackRate(_player, _playbackRate);
    _player.Start();
    _positionTimer.Start();
    PlayStateChanged?.Invoke(true, false);
    PublishNotificationState(isPlaying: true);
    return Task.CompletedTask;
  }

  /// <inheritdoc />
  public Task PauseAsync(CancellationToken ct = default)
  {
    if (_player is not null && _isPrepared && _player.IsPlaying)
    {
      _player.Pause();
    }

    _positionTimer.Stop();
    PlayStateChanged?.Invoke(false, false);
    PublishNotificationState(isPlaying: false);
    return Task.CompletedTask;
  }

  /// <inheritdoc />
  public Task SeekAsync(double positionSeconds, CancellationToken ct = default)
  {
    if (_player is not null && _isPrepared)
    {
      var targetMs = (int)Math.Max(0, positionSeconds * 1000);
      _player.SeekTo(targetMs);
      PositionChanged?.Invoke(positionSeconds);
      PublishNotificationState(isPlaying: _player.IsPlaying);
    }

    return Task.CompletedTask;
  }

  /// <inheritdoc />
  public Task SetPlaybackRateAsync(double rate, CancellationToken ct = default)
  {
    _playbackRate = rate;
    if (_player is not null && _isPrepared)
    {
      ApplyPlaybackRate(_player, rate);
      PublishNotificationState(isPlaying: _player.IsPlaying);
    }

    return Task.CompletedTask;
  }

  /// <inheritdoc />
  public Task StopAsync(CancellationToken ct = default)
  {
    _positionTimer.Stop();
    ReleasePlayerOnly();
    AbandonAudioFocus();
    UnregisterNoisyReceiver();
    LiturgAudioForegroundService.RequestStop(_context);
    PlayStateChanged?.Invoke(false, false);
    return Task.CompletedTask;
  }

  /// <inheritdoc />
  public void OnAudioFocusChange(AudioFocus focusChange)
  {
    if (focusChange is AudioFocus.Loss or AudioFocus.LossTransient)
    {
      _ = PauseAsync();
    }
  }

  private void OnPlayerPrepared(object? sender, EventArgs e)
  {
    if (_player is null)
    {
      return;
    }

    _isPrepared = true;
    var durationSeconds = _player.Duration > 0 ? _player.Duration / 1000.0 : (_currentSource?.DurationSeconds ?? 0);
    if (durationSeconds > 0)
    {
      DurationChanged?.Invoke(durationSeconds);
    }

    if (_pendingStartPositionSeconds > 0)
    {
      _player.SeekTo((int)(_pendingStartPositionSeconds * 1000));
    }

    if (_pendingAutoPlay)
    {
      _ = PlayAsync();
    }
    else
    {
      PlayStateChanged?.Invoke(false, false);
      PublishNotificationState(isPlaying: false);
    }
  }

  private void OnPlayerCompletion(object? sender, EventArgs e)
  {
    _positionTimer.Stop();
    PlayStateChanged?.Invoke(false, false);
    TrackEnded?.Invoke();
  }

  private void OnPlayerError(object? sender, MediaPlayer.ErrorEventArgs e)
  {
    _positionTimer.Stop();
    e.Handled = true;
    PlaybackError?.Invoke("Não foi possível reproduzir o áudio no momento.");
  }

  private void OnPositionTimerElapsed(object? sender, ElapsedEventArgs e)
  {
    if (_player is not null && _isPrepared && _player.IsPlaying)
    {
      PositionChanged?.Invoke(_player.CurrentPosition / 1000.0);
    }
  }

  private void PublishNotificationState(bool isPlaying)
  {
    if (_currentSource is null)
    {
      return;
    }

    var pos = _player is not null && _isPrepared ? _player.CurrentPosition / 1000.0 : 0;
    var dur = _player is not null && _isPrepared && _player.Duration > 0
      ? _player.Duration / 1000.0
      : _currentSource.DurationSeconds;

    LiturgAudioForegroundService.PublishState(
      _context,
      new LiturgAudioForegroundService.MediaNotificationSnapshot(
        Title: _currentSource.Title,
        Subtitle: _currentSource.Subtitle,
        PositionSeconds: pos,
        DurationSeconds: dur,
        PlaybackRate: _playbackRate,
        IsPlaying: isPlaying,
        CanGoPrevious: _currentSource.CanGoPrevious,
        CanGoNext: _currentSource.CanGoNext));
  }

  private static void ApplyPlaybackRate(MediaPlayer player, double rate)
  {
    if (!OperatingSystem.IsAndroidVersionAtLeast(23))
    {
      return;
    }

    try
    {
      var wasPlaying = player.IsPlaying;
      var parameters = player.PlaybackParams ?? new PlaybackParams();
      parameters.SetSpeed((float)rate);
      player.PlaybackParams = parameters;
      if (!wasPlaying && player.IsPlaying)
      {
        player.Pause();
      }
    }
    catch
    {
      // Alguns dispositivos antigos não suportam ajuste dinâmico de velocidade fora do estado ativo.
    }
  }

  private bool RequestAudioFocus()
  {
    if (_audioManager is null)
    {
      return true;
    }

    if (OperatingSystem.IsAndroidVersionAtLeast(26))
    {
      var attributes = new AudioAttributes.Builder()!
        .SetUsage(AudioUsageKind.Media)!
        .SetContentType(AudioContentType.Speech)!
        .Build()!;
      _audioFocusRequest = new AudioFocusRequestClass.Builder(AudioFocus.Gain)!
        .SetAudioAttributes(attributes)!
        .SetOnAudioFocusChangeListener(this)!
        .Build();
      return _audioFocusRequest is not null
        && _audioManager.RequestAudioFocus(_audioFocusRequest) == AudioFocusRequest.Granted;
    }

#pragma warning disable CA1422
    return _audioManager.RequestAudioFocus(this, global::Android.Media.Stream.Music, AudioFocus.Gain) == AudioFocusRequest.Granted;
#pragma warning restore CA1422
  }

  private void AbandonAudioFocus()
  {
    if (_audioManager is null)
    {
      return;
    }

    if (OperatingSystem.IsAndroidVersionAtLeast(26) && _audioFocusRequest is not null)
    {
      _audioManager.AbandonAudioFocusRequest(_audioFocusRequest);
      _audioFocusRequest = null;
    }
    else
    {
#pragma warning disable CA1422
      _audioManager.AbandonAudioFocus(this);
#pragma warning restore CA1422
    }
  }

  private void RegisterNoisyReceiver()
  {
    if (_noisyReceiverRegistered)
    {
      return;
    }

    try
    {
      var filter = new IntentFilter(AudioManager.ActionAudioBecomingNoisy);
      if (OperatingSystem.IsAndroidVersionAtLeast(33))
      {
        _context.RegisterReceiver(_noisyReceiver, filter, ReceiverFlags.NotExported);
      }
      else
      {
        _context.RegisterReceiver(_noisyReceiver, filter);
      }

      _noisyReceiverRegistered = true;
    }
    catch
    {
      // Melhor esforço.
    }
  }

  private void UnregisterNoisyReceiver()
  {
    if (!_noisyReceiverRegistered)
    {
      return;
    }

    try
    {
      _context.UnregisterReceiver(_noisyReceiver);
    }
    catch
    {
      // Ignora se já desregistrado.
    }
    finally
    {
      _noisyReceiverRegistered = false;
    }
  }

  private void ReleasePlayerOnly()
  {
    if (_player is null)
    {
      return;
    }

    _player.Prepared -= OnPlayerPrepared;
    _player.Completion -= OnPlayerCompletion;
    _player.Error -= OnPlayerError;

    try
    {
      if (_isPrepared && _player.IsPlaying)
      {
        _player.Stop();
      }

      _player.Release();
    }
    catch
    {
      // Ignora falhas de liberação nativa.
    }
    finally
    {
      _player.Dispose();
      _player = null;
      _isPrepared = false;
    }
  }

  /// <inheritdoc />
  public async ValueTask DisposeAsync()
  {
    await StopAsync();
    LiturgAudioForegroundService.RegisterRemoteCommandHandler(null);
    _positionTimer.Elapsed -= OnPositionTimerElapsed;
    _positionTimer.Dispose();
    Dispose();
  }

  private sealed class BecomingNoisyReceiver(Action onBecomingNoisy) : BroadcastReceiver
  {
    public override void OnReceive(Context? context, Intent? intent)
    {
      if (string.Equals(intent?.Action, AudioManager.ActionAudioBecomingNoisy, StringComparison.Ordinal))
      {
        onBecomingNoisy();
      }
    }
  }
}
#endif
