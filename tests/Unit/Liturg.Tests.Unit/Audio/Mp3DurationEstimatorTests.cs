using Liturg.Modules.Audio.Infrastructure.Tts;

namespace Liturg.Tests.Unit.Audio;

/// <summary>
/// Testes unitários do estimador puro de duração MP3 <see cref="Mp3DurationEstimator"/>.
/// </summary>
public sealed class Mp3DurationEstimatorTests
{
  [Fact]
  public void EstimateDurationSeconds_calculates_duration_for_valid_mpeg1_layer3_frames()
  {
    // MPEG-1 Layer III, 64 kbps (bitrateIndex=5), 44100 Hz (sampleRateIndex=0), padding=0:
    // frameLength = (144 * 64000 / 44100) = 208 bytes; cada frame = 1152/44100 = 0.0261224s.
    // 77 frames ~= 2.011s -> arredonda para 2s.
    var mp3 = BuildSyntheticMp3(frameCount: 77, includeId3v2Header: false);

    var duration = Mp3DurationEstimator.EstimateDurationSeconds(mp3);

    Assert.Equal(2, duration);
  }

  [Fact]
  public void EstimateDurationSeconds_skips_id3v2_tag_header()
  {
    // 115 frames ~= 3.004s -> arredonda para 3s.
    var mp3 = BuildSyntheticMp3(frameCount: 115, includeId3v2Header: true);

    var duration = Mp3DurationEstimator.EstimateDurationSeconds(mp3);

    Assert.Equal(3, duration);
  }

  [Fact]
  public void EstimateDurationSeconds_returns_null_for_empty_or_invalid_payload()
  {
    Assert.Null(Mp3DurationEstimator.EstimateDurationSeconds(ReadOnlySpan<byte>.Empty));
    Assert.Null(Mp3DurationEstimator.EstimateDurationSeconds("not-an-mp3-buffer"u8));
  }

  internal static byte[] BuildSyntheticMp3(int frameCount, bool includeId3v2Header)
  {
    const int frameLength = 208; // 144 * 64000 / 44100
    var id3Size = includeId3v2Header ? 20 : 0; // 10-byte header + 10-byte payload
    var buffer = new byte[id3Size + (frameCount * frameLength)];

    if (includeId3v2Header)
    {
      buffer[0] = (byte)'I';
      buffer[1] = (byte)'D';
      buffer[2] = (byte)'3';
      buffer[3] = 3; // v2.3
      buffer[9] = 10; // payload length = 10
    }

    for (var i = 0; i < frameCount; i++)
    {
      var offset = id3Size + (i * frameLength);
      // 0xFF 0xFB = Sync(11b) + MPEG1(11) + LayerIII(01) + NoCRC(1)
      // 0x50 = bitrateIndex 5 (64kbps) + sampleRateIndex 0 (44.1kHz) + padding 0
      buffer[offset] = 0xFF;
      buffer[offset + 1] = 0xFB;
      buffer[offset + 2] = 0x50;
      buffer[offset + 3] = 0xC0; // mono
    }

    return buffer;
  }
}
