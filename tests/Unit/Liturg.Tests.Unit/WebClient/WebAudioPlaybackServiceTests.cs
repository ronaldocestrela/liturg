using Liturg.Client.Shared.Abstractions;
using Liturg.SharedKernel;
using Liturg.Web.Client.Services;
using Microsoft.JSInterop;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Testes unitários para <see cref="WebAudioPlaybackService"/> (interop JS, avanço automático de playlist,
/// salto ±15s, velocidade e renovação transparente de Presigned URL expirada).
/// </summary>
public sealed class WebAudioPlaybackServiceTests
{
  [Fact]
  public async Task LoadPlaylist_e_OnTrackEnded_avanca_automaticamente_para_proxima_faixa()
  {
    var js = new RecordingJsRuntime();
    var clock = new AdjustableTimeProvider(new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero));
    await using var service = new WebAudioPlaybackService(js, clock);

    var tracks = new[]
    {
      Track("t1", "FirstReading", "https://media.liturg.test/1.mp3", clock.GetUtcNow().AddMinutes(15)),
      Track("t2", "Psalm", "https://media.liturg.test/2.mp3", clock.GetUtcNow().AddMinutes(15))
    };

    await service.LoadPlaylistAsync(tracks, startIndex: 0, isSampleMode: false, autoPlay: true);
    Assert.Equal(0, service.State.CurrentTrackIndex);
    Assert.Contains(js.Calls, c => c.Identifier == "liturgAudio.init");
    Assert.Contains(js.Calls, c => c.Identifier == "liturgAudio.loadTrack");

    await service.OnTrackEnded();

    Assert.Equal(1, service.State.CurrentTrackIndex);
    Assert.Equal("Psalm", service.State.CurrentTrack?.SectionKey);
    Assert.Equal(2, js.Calls.Count(c => c.Identifier == "liturgAudio.loadTrack"));
  }

  [Fact]
  public async Task PlayAsync_com_presigned_url_expirada_renova_url_e_retoma_da_posicao_atual()
  {
    var js = new RecordingJsRuntime();
    var clock = new AdjustableTimeProvider(new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero));
    await using var service = new WebAudioPlaybackService(js, clock);

    var track = Track("t1", "Gospel", "https://media.liturg.test/old.mp3", clock.GetUtcNow().AddMinutes(15));
    await service.LoadPlaylistAsync([track], autoPlay: false);
    service.OnDurationChanged(120);
    service.OnTimeUpdate(42.5);

    // Simula pausa maior que 15 minutos (Presigned URL expirada)
    clock.Advance(TimeSpan.FromMinutes(16));

    var refreshCount = 0;
    service.TrackUrlRefreshRequested += (expired, _) =>
    {
      refreshCount++;
      return Task.FromResult(Result.Success(expired with
      {
        AudioUrl = "https://media.liturg.test/fresh.mp3",
        ExpiresAtUtc = clock.GetUtcNow().AddMinutes(15)
      }));
    };

    await service.PlayAsync();

    Assert.Equal(1, refreshCount);
    Assert.Equal("https://media.liturg.test/fresh.mp3", service.State.CurrentTrack?.AudioUrl);
    var lastLoad = js.Calls.Last(c => c.Identifier == "liturgAudio.loadTrack");
    Assert.Equal("https://media.liturg.test/fresh.mp3", lastLoad.Args[0]);
    Assert.Equal(42.5, lastLoad.Args[5]);
  }

  [Fact]
  public async Task SkipRelativeAsync_e_SetPlaybackRateAsync_atualizam_estado_e_invocam_js()
  {
    var js = new RecordingJsRuntime();
    var clock = new AdjustableTimeProvider(new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero));
    await using var service = new WebAudioPlaybackService(js, clock);

    await service.LoadPlaylistAsync([Track("t1", "Gospel", "https://media.liturg.test/1.mp3", clock.GetUtcNow().AddMinutes(15))]);
    service.OnDurationChanged(100);
    service.OnTimeUpdate(20);

    await service.SkipRelativeAsync(15);
    Assert.Equal(35, service.State.PositionSeconds);

    await service.SkipRelativeAsync(-50);
    Assert.Equal(0, service.State.PositionSeconds);

    await service.SetPlaybackRateAsync(1.25);
    Assert.Equal(1.25, service.State.PlaybackRate);
    Assert.Contains(js.Calls, c => c.Identifier == "liturgAudio.setPlaybackRate" && Equals(c.Args[0], 1.25));
  }

  private static AudioTrackItem Track(string key, string section, string url, DateTimeOffset expiresAtUtc) =>
    new(Guid.NewGuid(), key, section, section, "Subtítulo", url, expiresAtUtc, 120);

  private sealed class AdjustableTimeProvider(DateTimeOffset now) : TimeProvider
  {
    private DateTimeOffset _now = now;
    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan delta) => _now = _now.Add(delta);
  }

  private sealed class RecordingJsRuntime : IJSRuntime
  {
    public List<(string Identifier, object?[] Args)> Calls { get; } = [];

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
      Calls.Add((identifier, args ?? []));
      return ValueTask.FromResult(default(TValue)!);
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
    {
      Calls.Add((identifier, args ?? []));
      return ValueTask.FromResult(default(TValue)!);
    }
  }
}
