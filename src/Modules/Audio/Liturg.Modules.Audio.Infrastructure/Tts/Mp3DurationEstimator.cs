namespace Liturg.Modules.Audio.Infrastructure.Tts;

/// <summary>
/// Estimador puro em C# da duração (em segundos) de buffers MP3 MPEG-1/2/2.5 Layer III, sem dependências nativas.
/// </summary>
public static class Mp3DurationEstimator
{
  private static readonly int[] Mpeg1Layer3Bitrates =
    [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 0];

  private static readonly int[] Mpeg2Layer3Bitrates =
    [0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160, 0];

  private static readonly int[] Mpeg1SampleRates = [44100, 48000, 32000, 0];
  private static readonly int[] Mpeg2SampleRates = [22050, 24000, 16000, 0];
  private static readonly int[] Mpeg25SampleRates = [11025, 12000, 8000, 0];

  /// <summary>
  /// Estima a duração total em segundos inteiros de um arquivo MP3 percorrendo seus cabeçalhos de frame MPEG.
  /// </summary>
  /// <param name="mp3Bytes">Conteúdo binário do arquivo MP3.</param>
  /// <returns>Duração arredondada em segundos inteiros, ou <c>null</c> quando não houver frames MP3 válidos.</returns>
  public static int? EstimateDurationSeconds(ReadOnlySpan<byte> mp3Bytes)
  {
    if (mp3Bytes.Length < 4)
    {
      return null;
    }

    var offset = SkipId3v2Tag(mp3Bytes);
    var totalSeconds = 0d;
    var validFrames = 0;

    while (offset + 4 <= mp3Bytes.Length)
    {
      // Sync word MPEG: 11 bits em 1 (0xFF seguido de 0xE0 mascarado).
      if (mp3Bytes[offset] != 0xFF || (mp3Bytes[offset + 1] & 0xE0) != 0xE0)
      {
        offset++;
        continue;
      }

      var versionBits = (mp3Bytes[offset + 1] >> 3) & 0x03;
      var layerBits = (mp3Bytes[offset + 1] >> 1) & 0x03;
      var bitrateIndex = (mp3Bytes[offset + 2] >> 4) & 0x0F;
      var sampleRateIndex = (mp3Bytes[offset + 2] >> 2) & 0x03;
      var padding = (mp3Bytes[offset + 2] >> 1) & 0x01;

      // Aceita MPEG 1 (3), MPEG 2 (2) ou MPEG 2.5 (0) com Layer III (1).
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

      var samplesPerFrame = isMpeg1 ? 1152 : 576;
      var frameLength = ((isMpeg1 ? 144 : 72) * (bitrateKbps * 1000) / sampleRate) + padding;

      if (frameLength < 4 || offset + frameLength > mp3Bytes.Length)
      {
        break;
      }

      totalSeconds += (double)samplesPerFrame / sampleRate;
      validFrames++;
      offset += frameLength;
    }

    if (validFrames == 0)
    {
      return null;
    }

    return Math.Max(1, (int)Math.Round(totalSeconds, MidpointRounding.AwayFromZero));
  }

  internal static int SkipId3v2Tag(ReadOnlySpan<byte> bytes)
  {
    if (bytes.Length >= 10 && bytes[0] == (byte)'I' && bytes[1] == (byte)'D' && bytes[2] == (byte)'3')
    {
      // Tamanho synchsafe de 28 bits nos bytes 6..9.
      var tagSize = ((bytes[6] & 0x7F) << 21)
        | ((bytes[7] & 0x7F) << 14)
        | ((bytes[8] & 0x7F) << 7)
        | (bytes[9] & 0x7F);

      var nextOffset = 10 + tagSize;
      return nextOffset < bytes.Length ? nextOffset : bytes.Length;
    }

    return 0;
  }
}
