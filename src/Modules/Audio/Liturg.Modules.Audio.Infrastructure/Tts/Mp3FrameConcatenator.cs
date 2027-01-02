namespace Liturg.Modules.Audio.Infrastructure.Tts;

/// <summary>
/// Concatenador puro em C# de buffers MP3 gerados com os mesmos parâmetros de codificação (ex.: <c>mp3_44100_64</c>),
/// removendo tags ID3v2/ID3v1 e frames de metadados Xing/Info intermediários para produzir um único fluxo MP3 contínuo.
/// </summary>
internal static class Mp3FrameConcatenator
{
  private static readonly int[] Mpeg1Layer3Bitrates =
    [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 0];

  private static readonly int[] Mpeg2Layer3Bitrates =
    [0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160, 0];

  private static readonly int[] Mpeg1SampleRates = [44100, 48000, 32000, 0];
  private static readonly int[] Mpeg2SampleRates = [22050, 24000, 16000, 0];
  private static readonly int[] Mpeg25SampleRates = [11025, 12000, 8000, 0];

  private static ReadOnlySpan<byte> XingMarker => "Xing"u8;
  private static ReadOnlySpan<byte> InfoMarker => "Info"u8;

  /// <summary>
  /// Concatena uma sequência ordenada de buffers MP3 em um único arquivo MP3 válido e contínuo.
  /// </summary>
  /// <param name="mp3Chunks">Lista ordenada de buffers MP3 não vazios.</param>
  /// <returns>Buffer MP3 consolidado.</returns>
  public static byte[] Concatenate(IReadOnlyList<byte[]> mp3Chunks)
  {
    ArgumentNullException.ThrowIfNull(mp3Chunks);

    if (mp3Chunks.Count == 0)
    {
      return [];
    }

    if (mp3Chunks.Count == 1)
    {
      return mp3Chunks[0];
    }

    var estimatedCapacity = 0;
    for (var i = 0; i < mp3Chunks.Count; i++)
    {
      estimatedCapacity += mp3Chunks[i].Length;
    }

    using var output = new MemoryStream(estimatedCapacity);

    for (var i = 0; i < mp3Chunks.Count; i++)
    {
      ReadOnlySpan<byte> slice = mp3Chunks[i];
      if (slice.Length == 0)
      {
        continue;
      }

      slice = StripTrailingId3v1(slice);

      if (i > 0)
      {
        var afterId3 = Mp3DurationEstimator.SkipId3v2Tag(slice);
        if (afterId3 < slice.Length)
        {
          slice = slice[afterId3..];
        }
        else
        {
          continue;
        }

        slice = SkipLeadingMetadataFrame(slice);
      }

      if (slice.Length > 0)
      {
        output.Write(slice);
      }
    }

    return output.ToArray();
  }

  private static ReadOnlySpan<byte> StripTrailingId3v1(ReadOnlySpan<byte> bytes)
  {
    if (bytes.Length >= 128
      && bytes[^128] == (byte)'T'
      && bytes[^127] == (byte)'A'
      && bytes[^126] == (byte)'G')
    {
      return bytes[..^128];
    }

    return bytes;
  }

  private static ReadOnlySpan<byte> SkipLeadingMetadataFrame(ReadOnlySpan<byte> bytes)
  {
    var offset = 0;
    while (offset + 4 <= bytes.Length)
    {
      if (bytes[offset] != 0xFF || (bytes[offset + 1] & 0xE0) != 0xE0)
      {
        offset++;
        continue;
      }

      var versionBits = (bytes[offset + 1] >> 3) & 0x03;
      var layerBits = (bytes[offset + 1] >> 1) & 0x03;
      var bitrateIndex = (bytes[offset + 2] >> 4) & 0x0F;
      var sampleRateIndex = (bytes[offset + 2] >> 2) & 0x03;
      var padding = (bytes[offset + 2] >> 1) & 0x01;

      if (versionBits == 1 || layerBits != 1 || bitrateIndex is 0 or 15 || sampleRateIndex == 3)
      {
        offset++;
        continue;
      }

      var isMpeg1 = versionBits == 3;
      var bitrateKbps = isMpeg1
        ? Mpeg1Layer3Bitrates[bitrateIndex]
        : Mpeg2Layer3Bitrates[bitrateIndex];

      var sampleRate = versionBits switch
      {
        3 => Mpeg1SampleRates[sampleRateIndex],
        2 => Mpeg2SampleRates[sampleRateIndex],
        0 => Mpeg25SampleRates[sampleRateIndex],
        _ => 0
      };

      if (bitrateKbps <= 0 || sampleRate <= 0)
      {
        offset++;
        continue;
      }

      var frameLength = ((isMpeg1 ? 144 : 72) * (bitrateKbps * 1000) / sampleRate) + padding;
      if (frameLength < 4 || offset + frameLength > bytes.Length)
      {
        return bytes;
      }

      var firstFrame = bytes.Slice(offset, frameLength);
      if (firstFrame.IndexOf(XingMarker) >= 0 || firstFrame.IndexOf(InfoMarker) >= 0)
      {
        return bytes[(offset + frameLength)..];
      }

      return bytes[offset..];
    }

    return bytes;
  }
}
