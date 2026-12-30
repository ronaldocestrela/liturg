#if ANDROID
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Media;
using Android.Media.Session;
using Android.OS;
using Liturg.Client.Shared.Abstractions;

namespace Liturg.Mobile.Platforms.Android.Audio;

/// <summary>
/// Serviço em primeiro plano (<c>FOREGROUND_SERVICE_MEDIA_PLAYBACK</c>) responsável por manter
/// a narração do LITURG ativa com a tela bloqueada ou em segundo plano, publicando a
/// <see cref="MediaSession"/> e a notificação persistente com controles de mídia (ADR-0057).
/// </summary>
[Service(
  Name = "app.liturg.LiturgAudioForegroundService",
  Exported = false,
  ForegroundServiceType = ForegroundService.TypeMediaPlayback)]
public sealed class LiturgAudioForegroundService : Service
{
  private const string ChannelId = "liturg_audio_playback";
  private const string ChannelName = "Narração LITURG";
  private const int NotificationId = 4107;

  internal const string ActionPlayPause = "app.liturg.audio.ACTION_PLAY_PAUSE";
  internal const string ActionPrevious = "app.liturg.audio.ACTION_PREVIOUS";
  internal const string ActionNext = "app.liturg.audio.ACTION_NEXT";
  internal const string ActionRewind15 = "app.liturg.audio.ACTION_REWIND_15";
  internal const string ActionForward15 = "app.liturg.audio.ACTION_FORWARD_15";
  internal const string ActionStop = "app.liturg.audio.ACTION_STOP";
  internal const string ActionRefresh = "app.liturg.audio.ACTION_REFRESH";

  private static readonly object Sync = new();
  private static LiturgAudioForegroundService? _instance;
  private static Action<NativeMediaRemoteCommand>? _remoteCommandHandler;
  private static MediaNotificationSnapshot _latestSnapshot = MediaNotificationSnapshot.Empty;

  private MediaSession? _mediaSession;

  /// <summary>
  /// Registra o receptor de comandos remotos vindos da tela bloqueada, notificação ou Bluetooth.
  /// </summary>
  /// <param name="handler">Callback de comando remoto.</param>
  internal static void RegisterRemoteCommandHandler(Action<NativeMediaRemoteCommand>? handler)
  {
    lock (Sync)
    {
      _remoteCommandHandler = handler;
    }
  }

  /// <summary>
  /// Atualiza o estado da notificação persistente e da <see cref="MediaSession"/> e garante que o serviço esteja ativo.
  /// </summary>
  internal static void PublishState(Context context, MediaNotificationSnapshot snapshot)
  {
    LiturgAudioForegroundService? active;
    lock (Sync)
    {
      _latestSnapshot = snapshot;
      active = _instance;
    }

    if (active is not null)
    {
      active.ApplySnapshot(snapshot);
      return;
    }

    var intent = new Intent(context, typeof(LiturgAudioForegroundService));
    intent.SetAction(ActionRefresh);
    if (OperatingSystem.IsAndroidVersionAtLeast(26))
    {
      context.StartForegroundService(intent);
    }
    else
    {
      context.StartService(intent);
    }
  }

  /// <summary>
  /// Encerra o serviço em primeiro plano e remove a notificação persistente de mídia.
  /// </summary>
  internal static void RequestStop(Context context)
  {
    LiturgAudioForegroundService? active;
    lock (Sync)
    {
      _latestSnapshot = MediaNotificationSnapshot.Empty;
      active = _instance;
    }

    if (active is not null)
    {
      active.StopForegroundAndSelf();
    }
    else
    {
      var intent = new Intent(context, typeof(LiturgAudioForegroundService));
      context.StopService(intent);
    }
  }

  /// <inheritdoc />
  public override IBinder? OnBind(Intent? intent) => null;

  /// <inheritdoc />
  public override void OnCreate()
  {
    base.OnCreate();
    lock (Sync)
    {
      _instance = this;
    }

    EnsureNotificationChannel();
    _mediaSession = new MediaSession(this, "LiturgAudioSession");
    _mediaSession.SetCallback(new SessionCallback(DispatchRemoteCommand));
    _mediaSession.Active = true;
  }

  /// <inheritdoc />
  public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
  {
    switch (intent?.Action)
    {
      case ActionPlayPause:
        DispatchRemoteCommand(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.TogglePlayPause));
        break;
      case ActionPrevious:
        DispatchRemoteCommand(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.Previous));
        break;
      case ActionNext:
        DispatchRemoteCommand(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.Next));
        break;
      case ActionRewind15:
        DispatchRemoteCommand(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.SkipBackward15));
        break;
      case ActionForward15:
        DispatchRemoteCommand(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.SkipForward15));
        break;
      case ActionStop:
        DispatchRemoteCommand(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.Stop));
        StopForegroundAndSelf();
        return StartCommandResult.NotSticky;
    }

    MediaNotificationSnapshot snapshot;
    lock (Sync)
    {
      snapshot = _latestSnapshot;
    }

    ApplySnapshot(snapshot);
    return StartCommandResult.NotSticky;
  }

  /// <inheritdoc />
  public override void OnDestroy()
  {
    lock (Sync)
    {
      if (ReferenceEquals(_instance, this))
      {
        _instance = null;
      }
    }

    if (_mediaSession is not null)
    {
      _mediaSession.Active = false;
      _mediaSession.Release();
      _mediaSession.Dispose();
      _mediaSession = null;
    }

    base.OnDestroy();
  }

  private void ApplySnapshot(MediaNotificationSnapshot snapshot)
  {
    if (_mediaSession is null)
    {
      return;
    }

    var metadata = new MediaMetadata.Builder()
      .PutString(MediaMetadata.MetadataKeyTitle, snapshot.Title)!
      .PutString(MediaMetadata.MetadataKeyArtist, "LITURG")!
      .PutString(MediaMetadata.MetadataKeyAlbum, snapshot.Subtitle)!
      .PutLong(MediaMetadata.MetadataKeyDuration, (long)Math.Max(0, snapshot.DurationSeconds * 1000))!
      .Build();
    _mediaSession.SetMetadata(metadata);

    var actions = PlaybackState.ActionPlay
      | PlaybackState.ActionPause
      | PlaybackState.ActionPlayPause
      | PlaybackState.ActionSeekTo
      | PlaybackState.ActionRewind
      | PlaybackState.ActionFastForward
      | PlaybackState.ActionStop;

    if (snapshot.CanGoPrevious)
    {
      actions |= PlaybackState.ActionSkipToPrevious;
    }

    if (snapshot.CanGoNext)
    {
      actions |= PlaybackState.ActionSkipToNext;
    }

    var stateCode = snapshot.IsPlaying
      ? PlaybackStateCode.Playing
      : PlaybackStateCode.Paused;

    var playbackState = new PlaybackState.Builder()
      .SetActions(actions)!
      .SetState(stateCode, (long)Math.Max(0, snapshot.PositionSeconds * 1000), (float)snapshot.PlaybackRate)!
      .Build();
    _mediaSession.SetPlaybackState(playbackState);

    var notification = BuildNotification(snapshot);
    if (OperatingSystem.IsAndroidVersionAtLeast(29))
    {
      StartForeground(NotificationId, notification, ForegroundService.TypeMediaPlayback);
    }
    else
    {
      StartForeground(NotificationId, notification);
    }
  }

  private Notification BuildNotification(MediaNotificationSnapshot snapshot)
  {
    var builder = OperatingSystem.IsAndroidVersionAtLeast(26)
      ? new Notification.Builder(this, ChannelId)
      : new Notification.Builder(this);

    var playPauseIcon = snapshot.IsPlaying
      ? global::Android.Resource.Drawable.IcMediaPause
      : global::Android.Resource.Drawable.IcMediaPlay;
    var playPauseLabel = snapshot.IsPlaying ? "Pausar" : "Reproduzir";

    builder
      .SetContentTitle(snapshot.Title)
      .SetContentText(snapshot.Subtitle)
      .SetSmallIcon(global::Android.Resource.Drawable.IcMediaPlay)
      .SetOngoing(snapshot.IsPlaying)
      .SetVisibility(NotificationVisibility.Public)
      .AddAction(BuildAction(global::Android.Resource.Drawable.IcMediaRew, "-15s", ActionRewind15, 1))
      .AddAction(BuildAction(playPauseIcon, playPauseLabel, ActionPlayPause, 2))
      .AddAction(BuildAction(global::Android.Resource.Drawable.IcMediaFf, "+15s", ActionForward15, 3));

    if (snapshot.CanGoNext)
    {
      builder.AddAction(BuildAction(global::Android.Resource.Drawable.IcMediaNext, "Próxima", ActionNext, 4));
    }

    var style = new Notification.MediaStyle()
      .SetShowActionsInCompactView(0, 1, 2)!;
    if (_mediaSession is not null)
    {
      style.SetMediaSession(_mediaSession.SessionToken);
    }

    builder.SetStyle(style);
    return builder.Build();
  }

  private Notification.Action BuildAction(int iconResId, string title, string action, int requestCode)
  {
    var intent = new Intent(this, typeof(LiturgAudioForegroundService));
    intent.SetAction(action);
    var flags = PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable;
    var pendingIntent = PendingIntent.GetService(this, requestCode, intent, flags);
    var icon = global::Android.Graphics.Drawables.Icon.CreateWithResource(this, iconResId);
    return new Notification.Action.Builder(icon, title, pendingIntent).Build();
  }

  private void EnsureNotificationChannel()
  {
    if (!OperatingSystem.IsAndroidVersionAtLeast(26))
    {
      return;
    }

    var manager = (NotificationManager?)GetSystemService(NotificationService);
    if (manager is null || manager.GetNotificationChannel(ChannelId) is not null)
    {
      return;
    }

    var channel = new NotificationChannel(ChannelId, ChannelName, NotificationImportance.Low)
    {
      Description = "Controles de reprodução da Liturgia da Palavra e do Desafio Bíblico."
    };
    manager.CreateNotificationChannel(channel);
  }

  private void StopForegroundAndSelf()
  {
    if (OperatingSystem.IsAndroidVersionAtLeast(24))
    {
      StopForeground(StopForegroundFlags.Remove);
    }
    else
    {
#pragma warning disable CA1422
      StopForeground(true);
#pragma warning restore CA1422
    }

    StopSelf();
  }

  private static void DispatchRemoteCommand(NativeMediaRemoteCommand command)
  {
    Action<NativeMediaRemoteCommand>? handler;
    lock (Sync)
    {
      handler = _remoteCommandHandler;
    }

    handler?.Invoke(command);
  }

  private sealed class SessionCallback(Action<NativeMediaRemoteCommand> dispatch) : MediaSession.Callback
  {
    public override void OnPlay() => dispatch(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.Play));
    public override void OnPause() => dispatch(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.Pause));
    public override void OnSkipToNext() => dispatch(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.Next));
    public override void OnSkipToPrevious() => dispatch(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.Previous));
    public override void OnFastForward() => dispatch(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.SkipForward15));
    public override void OnRewind() => dispatch(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.SkipBackward15));
    public override void OnSeekTo(long pos) => dispatch(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.SeekTo, pos / 1000.0));
    public override void OnStop() => dispatch(new NativeMediaRemoteCommand(NativeMediaRemoteCommandKind.Stop));
  }

  internal sealed record MediaNotificationSnapshot(
    string Title,
    string Subtitle,
    double PositionSeconds,
    double DurationSeconds,
    double PlaybackRate,
    bool IsPlaying,
    bool CanGoPrevious,
    bool CanGoNext)
  {
    public static MediaNotificationSnapshot Empty { get; } = new("Narração LITURG", "LITURG", 0, 0, 1.0, false, false, false);
  }
}
#endif
