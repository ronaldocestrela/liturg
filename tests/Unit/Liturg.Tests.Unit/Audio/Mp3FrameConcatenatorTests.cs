using System.Text;
using Liturg.Modules.Audio.Infrastructure.Tts;

namespace Liturg.Tests.Unit.Audio;

/// <summary>
/// Testes unitários para <see cref="Mp3FrameConcatenator"/> (remoção de ID3v2/ID3v1/Xing intermediários e preservação da duração total).
/// </summary>
public sealed class Mp3FrameConcatenatorTests
{
  [Fact]
  public void Concatenate_single_chunk_returns_original_buffer()
  {
    var single = Mp3DurationEstimatorTests.BuildSyntheticMp3(frameCount: 39, includeId3v2Header: true);

    var result = Mp3FrameConcatenator.Concatenate([single]);

    Assert.Same(single, result);
  }

  [Fact]
  public void Concatenate_multiple_chunks_strips_intermediate_id3v2_and_trailing_id3v1_preserving_total_duration()
  {
    // 39 frames @ 44.1kHz MPEG-1 Layer III ~= 1.018s cada; 3 chunks = 117 frames ~= 3.05s -> 3s.
    var chunk1 = AppendId3v1Tag(Mp3DurationEstimatorTests.BuildSyntheticMp3(frameCount: 39, includeId3v2Header: true));
    var chunk2 = AppendId3v1Tag(Mp3DurationEstimatorTests.BuildSyntheticMp3(frameCount: 39, includeId3v2Header: true));
    var chunk3 = AppendId3v1Tag(Mp3DurationEstimatorTests.BuildSyntheticMp3(frameCount: 39, includeId3v2Header: true));

    var merged = Mp3FrameConcatenator.Concatenate([chunk1, chunk2, chunk3]);

    // Deve manter apenas o ID3v2 inicial (no offset 0) e nenhum ID3v2/ID3v1 intermediário.
    Assert.Equal((byte)'I', merged[0]);
    Assert.Equal((byte)'D', merged[1]);
    Assert.Equal((byte)'3', merged[2]);
    Assert.True(merged.Length < chunk1.Length + chunk2.Length + chunk3.Length);

    var duration = Mp3DurationEstimator.EstimateDurationSeconds(merged);
    Assert.Equal(3, duration);
  }

  [Fact]
  public void Concatenate_skips_leading_xing_metadata_frame_on_subsequent_chunks()
  {
    var chunk1 = Mp3DurationEstimatorTests.BuildSyntheticMp3(frameCount: 39, includeId3v2Header: false);
    var chunk2Raw = Mp3DurationEstimatorTests.BuildSyntheticMp3(frameCount: 40, includeId3v2Header: false);

    // Injeta marcador "Xing" dentro do 1º frame do chunk 2 (offset 36 do frame MPEG-1 Layer III).
    var xingBytes = Encoding.ASCII.GetBytes("Xing");
    Array.Copy(xingBytes, 0, chunk2Raw, 36, xingBytes.Length);

    var merged = Mp3FrameConcatenator.Concatenate([chunk1, chunk2Raw]);

    // 1º frame (208 bytes = 144 * 64000 / 44100) do chunk 2 deve ter sido removido, restando 39 + 39 = 78 frames ~= 2.03s -> 2s.
    Assert.Equal(chunk1.Length + chunk2Raw.Length - 208, merged.Length);
    Assert.Equal(2, Mp3DurationEstimator.EstimateDurationSeconds(merged));
  }

  private static byte[] AppendId3v1Tag(byte[] mp3)
  {
    var withTag = new byte[mp3.Length + 128];
    Buffer.BlockCopy(mp3, 0, withTag, 0, mp3.Length);
    withTag[mp3.Length] = (byte)'T';
    withTag[mp3.Length + 1] = (byte)'A';
    withTag[mp3.Length + 2] = (byte)'G';
    return withTag;
  }
}
