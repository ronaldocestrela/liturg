#if !ANDROID && !IOS && !MACCATALYST
using Liturg.Client.Shared.Abstractions;

namespace Liturg.Mobile.Services;

/// <summary>
/// Implementação segura de fallback de <see cref="INativeAudioPlatformPlayer"/> para alvos desktop auxiliares.
/// </summary>
public sealed class FallbackNativeAudioPlayer : INativeAudioPlatformPlayer
{
  /// <inheritdoc />
  public event Action<double>? PositionChanged { add { } remove { } }

  /// <inheritdoc />
  public event Action<double>? DurationChanged { add { } remove { } }

  /// <inheritdoc />
  public event Action<bool, bool>? PlayStateChanged;

  /// <inheritdoc />
  public event Action? TrackEnded { add { } remove { } }

  /// <inheritdoc />
  public event Action<string>? PlaybackError { add { } remove { } }

  /// <inheritdoc />
  public event Action<NativeMediaRemoteCommand>? RemoteCommandReceived { add { } remove { } }

  /// <inheritdoc />
  public Task LoadAsync(NativeAudioSource source, double playbackRate, bool autoPlay, double startPositionSeconds, CancellationToken ct = default)
  {
    PlayStateChanged?.Invoke(autoPlay, false);
    return Task.CompletedTask;
  }

  /// <inheritdoc />
  public Task PlayAsync(CancellationToken ct = default)
  {
    PlayStateChanged?.Invoke(true, false);
    return Task.CompletedTask;
  }

  /// <inheritdoc />
  public Task PauseAsync(CancellationToken ct = default)
  {
    PlayStateChanged?.Invoke(false, false);
    return Task.CompletedTask;
  }

  /// <inheritdoc />
  public Task SeekAsync(double positionSeconds, CancellationToken ct = default) => Task.CompletedTask;

  /// <inheritdoc />
  public Task SetPlaybackRateAsync(double rate, CancellationToken ct = default) => Task.CompletedTask;

  /// <inheritdoc />
  public Task StopAsync(CancellationToken ct = default)
  {
    PlayStateChanged?.Invoke(false, false);
    return Task.CompletedTask;
  }

  /// <inheritdoc />
  public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
#endif
