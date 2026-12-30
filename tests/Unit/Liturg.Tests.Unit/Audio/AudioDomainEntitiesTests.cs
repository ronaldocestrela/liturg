using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Audio.Domain.Entities;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Audio;

/// <summary>
/// Testes unitários das entidades <see cref="AudioTrack"/> e <see cref="TtsUsageEvent"/> (ADR-0055 e ADR-0056).
/// </summary>
public sealed class AudioDomainEntitiesTests
{
  private static readonly string ValidHash = new('a', 64);
  private static readonly DateTimeOffset Now = new(2026, 12, 29, 10, 0, 0, TimeSpan.Zero);

  [Fact]
  public void AudioTrack_CreateGenerating_with_valid_data_succeeds_and_transitions_to_ready()
  {
    var created = AudioTrack.CreateGenerating(
      AudioTrackScope.BibleChapter,
      "bible:chapter:1",
      ValidHash.ToUpperInvariant(),
      "voice-liturg-01",
      AudioModule.DefaultModelId,
      "v1",
      "bible/chapter-1.mp3",
      1250,
      Now);

    Assert.True(created.IsSuccess);
    var track = created.Value;
    Assert.Equal(AudioTrackStatus.Generating, track.Status);
    Assert.Equal(ValidHash, track.ContentHash);
    Assert.Equal(AudioTrack.DefaultMimeType, track.MimeType);

    var ready = track.MarkReady("bible/chapter-1.mp3", 95, 760_000, Now.AddSeconds(5));
    Assert.True(ready.IsSuccess);
    Assert.Equal(AudioTrackStatus.Ready, track.Status);
    Assert.Equal(95, track.DurationSeconds);
    Assert.Equal(760_000, track.FileSizeBytes);
    Assert.Null(track.ErrorMessage);
  }

  [Fact]
  public void AudioTrack_CreateGenerating_rejects_invalid_hash_or_resource_key_via_Result()
  {
    var badHash = AudioTrack.CreateGenerating(
      AudioTrackScope.LiturgySection,
      "liturgy:2026-12-29:gospel",
      "not-a-sha256",
      "voice-1",
      AudioModule.DefaultModelId,
      "v1",
      "liturgy/2026-12-29/gospel.mp3",
      300,
      Now);

    Assert.True(badHash.IsFailure);
    Assert.Equal(AudioErrors.InvalidContentHash.Code, badHash.Error.Code);
    Assert.Equal(ErrorType.Validation, badHash.Error.ErrorType);

    var badKey = AudioTrack.CreateGenerating(
      AudioTrackScope.LiturgySection,
      "   ",
      ValidHash,
      "voice-1",
      AudioModule.DefaultModelId,
      "v1",
      "liturgy/2026-12-29/gospel.mp3",
      300,
      Now);

    Assert.True(badKey.IsFailure);
    Assert.Equal(AudioErrors.InvalidResourceKey.Code, badKey.Error.Code);
  }

  [Fact]
  public void AudioTrack_MarkFailed_sets_status_and_truncates_long_messages()
  {
    var track = AudioTrack.CreateGenerating(
      AudioTrackScope.BibleChapter,
      "bible:chapter:2",
      ValidHash,
      "voice-1",
      AudioModule.DefaultModelId,
      "v1",
      "bible/chapter-2.mp3",
      800,
      Now).Value;

    var longMessage = new string('x', 800);
    var failed = track.MarkFailed(longMessage, Now.AddSeconds(2));

    Assert.True(failed.IsSuccess);
    Assert.Equal(AudioTrackStatus.Failed, track.Status);
    Assert.NotNull(track.ErrorMessage);
    Assert.Equal(512, track.ErrorMessage!.Length);
  }

  [Fact]
  public void TtsUsageEvent_Create_validates_metrics_and_rounds_cost()
  {
    var valid = TtsUsageEvent.Create(
      Guid.NewGuid(),
      TtsTriggerSource.OnDemand,
      "bible:chapter:1",
      "ElevenLabs",
      AudioModule.DefaultModelId,
      "voice-1",
      1500,
      0.12345678m,
      cacheHit: false,
      Now);

    Assert.True(valid.IsSuccess);
    Assert.Equal(0.123457m, valid.Value.EstimatedCostUsd);

    var invalid = TtsUsageEvent.Create(
      null,
      TtsTriggerSource.DailyJob,
      "liturgy:2026-12-29:gospel",
      "ElevenLabs",
      AudioModule.DefaultModelId,
      "voice-1",
      -10,
      0m,
      cacheHit: false,
      Now);

    Assert.True(invalid.IsFailure);
    Assert.Equal(AudioErrors.InvalidUsageMetrics.Code, invalid.Error.Code);
  }
}
