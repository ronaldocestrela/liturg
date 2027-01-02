using Liturg.Client.Shared.Abstractions;
using Liturg.SharedKernel;
using Microsoft.JSInterop;

namespace Liturg.Web.Client.Services;

/// <summary>
/// Motor de reprodução de áudio Web/PWA sobre elemento HTML5 <c>&lt;audio&gt;</c> via JS interop (<c>window.liturgAudio</c>),
/// com suporte a streaming HTTP Range direto do MinIO, avanço automático de playlist, renovação de Presigned URLs
/// e integração com a <c>MediaSession API</c> do navegador (ADR-0057).
/// </summary>
/// <param name="js">Runtime JS do Blazor WebAssembly.</param>
/// <param name="timeProvider">Provedor de relógio UTC opcional para verificação de expiração de Presigned URLs (padrão <see cref="TimeProvider.System"/>).</param>
public sealed class WebAudioPlaybackService(IJSRuntime js, TimeProvider? timeProvider = null) : IAudioPlaybackService
{
  private static readonly TimeSpan ExpirySafetyMargin = TimeSpan.FromSeconds(30);
  private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

  private DotNetObjectReference<WebAudioPlaybackService>? _dotNetRef;
  private bool _initialized;
  private bool _retriedExpiredErrorForCurrentTrack;

  /// <inheritdoc />
  public AudioPlayerState State { get; private set; } = AudioPlayerState.Empty;

  /// <inheritdoc />
  public bool SupportsOfflineDownload => false;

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

    await EnsureInitializedAsync(ct);
    await LoadCurrentTrackInternalAsync(startPositionSeconds: 0, autoPlay, ct);
  }

  /// <inheritdoc />
  public async Task PlayAsync(CancellationToken ct = default)
  {
    if (!State.HasActivePlaylist || State.CurrentTrack is not { } current)
    {
      return;
    }

    await EnsureInitializedAsync(ct);

    if (IsUrlExpiredOrNearExpiry(current))
    {
      var refreshed = await TryRefreshCurrentTrackAsync(ct);
      if (!refreshed)
      {
        return;
      }

      await LoadCurrentTrackInternalAsync(State.PositionSeconds, autoPlay: true, ct);
      return;
    }

    State = State with { IsBuffering = true, ErrorMessage = null };
    NotifyChanged();
    await SafeInvokeVoidAsync("liturgAudio.play", ct);
  }

  /// <inheritdoc />
  public async Task PauseAsync(CancellationToken ct = default)
  {
    if (!State.HasActivePlaylist)
    {
      return;
    }

    await SafeInvokeVoidAsync("liturgAudio.pause", ct);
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
    await SafeInvokeVoidAsync("liturgAudio.seek", ct, clamped);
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
      IsBuffering = true,
      PositionSeconds = 0,
      DurationSeconds = nextTrack.DurationSeconds ?? 0,
      ErrorMessage = null
    };
    _retriedExpiredErrorForCurrentTrack = false;
    NotifyChanged();

    await EnsureInitializedAsync(ct);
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
      IsBuffering = true,
      PositionSeconds = 0,
      DurationSeconds = prevTrack.DurationSeconds ?? 0,
      ErrorMessage = null
    };
    _retriedExpiredErrorForCurrentTrack = false;
    NotifyChanged();

    await EnsureInitializedAsync(ct);
    await LoadCurrentTrackInternalAsync(startPositionSeconds: 0, autoPlay: true, ct);
  }

  /// <inheritdoc />
  public async Task SetPlaybackRateAsync(double rate, CancellationToken ct = default)
  {
    var normalized = AudioPlayerState.SupportedRates.Contains(rate) ? rate : 1.0;
    State = State with { PlaybackRate = normalized };
    NotifyChanged();
    await SafeInvokeVoidAsync("liturgAudio.setPlaybackRate", ct, normalized);
  }

  /// <inheritdoc />
  public async Task StopAndClearAsync(CancellationToken ct = default)
  {
    await SafeInvokeVoidAsync("liturgAudio.stop", ct);
    State = AudioPlayerState.Empty with { PlaybackRate = State.PlaybackRate };
    _retriedExpiredErrorForCurrentTrack = false;
    NotifyChanged();
  }

  /// <summary>
  /// Callback invocado pelo JS interop quando a posição atual de reprodução muda.
  /// </summary>
  /// <param name="seconds">Instante atual em segundos.</param>
  [JSInvokable]
  public void OnTimeUpdate(double seconds)
  {
    if (!State.HasActivePlaylist)
    {
      return;
    }

    State = State with { PositionSeconds = Math.Max(0, seconds) };
    NotifyChanged();
  }

  /// <summary>
  /// Callback invocado pelo JS interop quando a duração real da faixa é conhecida.
  /// </summary>
  /// <param name="durationSeconds">Duração total em segundos.</param>
  [JSInvokable]
  public void OnDurationChanged(double durationSeconds)
  {
    if (!State.HasActivePlaylist || durationSeconds <= 0)
    {
      return;
    }

    State = State with { DurationSeconds = durationSeconds };
    NotifyChanged();
  }

  /// <summary>
  /// Callback invocado pelo JS interop quando o estado de reprodução muda.
  /// </summary>
  /// <param name="isPlaying">Indica se está tocando.</param>
  /// <param name="isBuffering">Indica se está em buffer.</param>
  [JSInvokable]
  public void OnPlayStateChanged(bool isPlaying, bool isBuffering)
  {
    if (!State.HasActivePlaylist)
    {
      return;
    }

    State = State with { IsPlaying = isPlaying, IsBuffering = isBuffering };
    NotifyChanged();
  }

  /// <summary>
  /// Callback invocado pelo JS interop para atualização de buffer.
  /// </summary>
  /// <param name="isBuffering">Indica se o elemento de mídia está aguardando dados.</param>
  [JSInvokable]
  public void OnBufferingChanged(bool isBuffering)
  {
    if (!State.HasActivePlaylist)
    {
      return;
    }

    State = State with { IsBuffering = isBuffering };
    NotifyChanged();
  }

  /// <summary>
  /// Callback invocado pelo JS interop quando a faixa atual chega ao fim, avançando automaticamente na playlist.
  /// </summary>
  [JSInvokable]
  public async Task OnTrackEnded()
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

  /// <summary>
  /// Callback invocado pelo JS interop quando ocorre erro de mídia (tenta renovar a Presigned URL uma vez antes de reportar).
  /// </summary>
  /// <param name="mediaErrorCode">Código numérico de erro do elemento HTML5 Audio.</param>
  [JSInvokable]
  public async Task OnMediaError(int mediaErrorCode)
  {
    if (!State.HasActivePlaylist)
    {
      return;
    }

    if (!_retriedExpiredErrorForCurrentTrack && TrackUrlRefreshRequested is not null)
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
      ErrorMessage = "Não foi possível reproduzir o áudio no momento. Verifique sua conexão e tente novamente."
    };
    NotifyChanged();
  }

  /// <summary>
  /// Callback da MediaSession API para reproduzir.
  /// </summary>
  [JSInvokable]
  public Task OnRemotePlay() => PlayAsync();

  /// <summary>
  /// Callback da MediaSession API para pausar.
  /// </summary>
  [JSInvokable]
  public Task OnRemotePause() => PauseAsync();

  /// <summary>
  /// Callback da MediaSession API para faixa anterior.
  /// </summary>
  [JSInvokable]
  public Task OnRemotePrevious() => PreviousTrackAsync();

  /// <summary>
  /// Callback da MediaSession API para próxima faixa.
  /// </summary>
  [JSInvokable]
  public Task OnRemoteNext() => NextTrackAsync();

  /// <summary>
  /// Callback da MediaSession API para salto relativo em segundos.
  /// </summary>
  /// <param name="deltaSeconds">Deslocamento relativo em segundos.</param>
  [JSInvokable]
  public Task OnRemoteSeekRelative(double deltaSeconds) => SkipRelativeAsync(deltaSeconds);

  private async Task LoadCurrentTrackInternalAsync(double startPositionSeconds, bool autoPlay, CancellationToken ct)
  {
    if (State.CurrentTrack is not { } current)
    {
      return;
    }

    if (IsUrlExpiredOrNearExpiry(current))
    {
      var refreshed = await TryRefreshCurrentTrackAsync(ct);
      if (!refreshed)
      {
        return;
      }

      current = State.CurrentTrack!;
    }

    await SafeInvokeVoidAsync(
      "liturgAudio.loadTrack",
      ct,
      current.AudioUrl,
      current.Title,
      current.Subtitle ?? string.Empty,
      State.PlaybackRate,
      autoPlay,
      startPositionSeconds);
  }

  private bool IsUrlExpiredOrNearExpiry(AudioTrackItem track) =>
    string.IsNullOrWhiteSpace(track.AudioUrl)
    || track.ExpiresAtUtc <= _timeProvider.GetUtcNow().Add(ExpirySafetyMargin);

  private async Task<bool> TryRefreshCurrentTrackAsync(CancellationToken ct)
  {
    if (TrackUrlRefreshRequested is null || State.CurrentTrack is not { } current)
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

  private async Task EnsureInitializedAsync(CancellationToken ct)
  {
    if (_initialized)
    {
      return;
    }

    _dotNetRef ??= DotNetObjectReference.Create(this);
    await SafeInvokeVoidAsync("liturgAudio.init", ct, _dotNetRef);
    _initialized = true;
  }

  private async Task SafeInvokeVoidAsync(string identifier, CancellationToken ct, params object?[] args)
  {
    try
    {
      await js.InvokeVoidAsync(identifier, ct, args);
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException)
    {
      // Em ambientes sem interop JS ativo, ignora com segurança.
    }
  }

  private void NotifyChanged() => StateChanged?.Invoke();

  /// <inheritdoc />
  public async ValueTask DisposeAsync()
  {
    if (_initialized)
    {
      await SafeInvokeVoidAsync("liturgAudio.dispose", CancellationToken.None);
      _initialized = false;
    }

    _dotNetRef?.Dispose();
    _dotNetRef = null;
  }
}
