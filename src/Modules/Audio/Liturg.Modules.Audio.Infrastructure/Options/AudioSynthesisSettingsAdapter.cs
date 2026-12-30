using Liturg.Modules.Audio.Application.Contracts;
using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Audio.Infrastructure.Tts;
using Microsoft.Extensions.Options;

namespace Liturg.Modules.Audio.Infrastructure.Options;

/// <summary>
/// Adaptador somente leitura que expõe <see cref="AudioElevenLabsOptions"/>, <see cref="AudioMinioOptions"/>
/// e <see cref="AudioLimitsOptions"/> para a camada <c>Audio.Application</c>.
/// </summary>
/// <param name="elevenLabsOptions">Opções do provedor TTS ElevenLabs.</param>
/// <param name="minioOptions">Opções do armazenamento MinIO/S3.</param>
/// <param name="limitsOptions">Opções de guardrails de custo e cota diária.</param>
public sealed class AudioSynthesisSettingsAdapter(
  IOptions<AudioElevenLabsOptions> elevenLabsOptions,
  IOptions<AudioMinioOptions> minioOptions,
  IOptions<AudioLimitsOptions> limitsOptions) : IAudioSynthesisSettings
{
  /// <inheritdoc />
  public string VoiceId =>
    string.IsNullOrWhiteSpace(elevenLabsOptions.Value.VoiceId)
      ? "default"
      : elevenLabsOptions.Value.VoiceId.Trim();

  /// <inheritdoc />
  public string ModelId =>
    string.IsNullOrWhiteSpace(elevenLabsOptions.Value.ModelId)
      ? AudioModule.DefaultModelId
      : elevenLabsOptions.Value.ModelId.Trim();

  /// <inheritdoc />
  public string OutputFormat =>
    string.IsNullOrWhiteSpace(elevenLabsOptions.Value.OutputFormat)
      ? AudioModule.DefaultOutputFormat
      : elevenLabsOptions.Value.OutputFormat.Trim();

  /// <inheritdoc />
  public TimeSpan PresignedUrlTtl =>
    TimeSpan.FromMinutes(Math.Clamp(minioOptions.Value.PresignedUrlTtlMinutes, 1, 60));

  /// <inheritdoc />
  public int MaxOnDemandGenerationsPerUserPerDay =>
    Math.Max(0, limitsOptions.Value.MaxOnDemandGenerationsPerUserPerDay);

  /// <inheritdoc />
  public long MonthlyCharacterBudget =>
    Math.Max(0, limitsOptions.Value.MonthlyCharacterBudget);

  /// <inheritdoc />
  public decimal EstimatedUsdPer1000Characters =>
    ModelId.Contains("flash", StringComparison.OrdinalIgnoreCase)
      ? 0.11m
      : 0.22m;
}

/// <summary>
/// Adaptador que expõe <see cref="Mp3DurationEstimator"/> através da abstração <see cref="IMp3DurationCalculator"/>.
/// </summary>
public sealed class Mp3DurationCalculatorAdapter : IMp3DurationCalculator
{
  /// <inheritdoc />
  public int? EstimateDurationSeconds(ReadOnlySpan<byte> mp3Bytes) =>
    Mp3DurationEstimator.EstimateDurationSeconds(mp3Bytes);
}
