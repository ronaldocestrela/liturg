using Liturg.SharedKernel;

namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Implementação segura sem efeitos colaterais de <see cref="IAudioPlaybackService"/> para pré-renderização SSR
/// e hosts que ainda não registraram um motor de áudio nativo.
/// </summary>
public sealed class NullAudioPlaybackService : IAudioPlaybackService
{
  /// <inheritdoc />
  public AudioPlayerState State => AudioPlayerState.Empty;

  /// <inheritdoc />
  public bool SupportsOfflineDownload => false;

  /// <inheritdoc />
  public event Action? StateChanged
  {
    add { }
    remove { }
  }

  /// <inheritdoc />
  public event Func<AudioTrackItem, CancellationToken, Task<Result<AudioTrackItem>>>? TrackUrlRefreshRequested
  {
    add { }
    remove { }
  }

  /// <inheritdoc />
  public Task LoadPlaylistAsync(
    IReadOnlyList<AudioTrackItem> tracks,
    int startIndex = 0,
    bool isSampleMode = false,
    bool autoPlay = true,
    CancellationToken ct = default) => Task.CompletedTask;

  /// <inheritdoc />
  public Task PlayAsync(CancellationToken ct = default) => Task.CompletedTask;

  /// <inheritdoc />
  public Task PauseAsync(CancellationToken ct = default) => Task.CompletedTask;

  /// <inheritdoc />
  public Task SeekAsync(double positionSeconds, CancellationToken ct = default) => Task.CompletedTask;

  /// <inheritdoc />
  public Task SkipRelativeAsync(double deltaSeconds, CancellationToken ct = default) => Task.CompletedTask;

  /// <inheritdoc />
  public Task NextTrackAsync(CancellationToken ct = default) => Task.CompletedTask;

  /// <inheritdoc />
  public Task PreviousTrackAsync(CancellationToken ct = default) => Task.CompletedTask;

  /// <inheritdoc />
  public Task SetPlaybackRateAsync(double rate, CancellationToken ct = default) => Task.CompletedTask;

  /// <inheritdoc />
  public Task StopAndClearAsync(CancellationToken ct = default) => Task.CompletedTask;

  /// <inheritdoc />
  public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
