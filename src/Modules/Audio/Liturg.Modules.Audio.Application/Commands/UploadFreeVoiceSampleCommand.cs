using System.Security.Cryptography;
using Liturg.Modules.Audio.Application.Contracts;
using Liturg.Modules.Audio.Application.Queries;
using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Audio.Domain.Contracts;
using Liturg.Modules.Audio.Domain.Entities;
using Liturg.Modules.Audio.Domain.Normalization;
using Liturg.SharedKernel;

namespace Liturg.Modules.Audio.Application.Commands;

/// <summary>
/// Caso de uso administrativo que publica ou atualiza a amostra fixa gratuita de voz (~15s) no MinIO e no catálogo <c>audio.AudioTracks</c>.
/// </summary>
/// <param name="trackRepository">Repositório de metadados de faixas.</param>
/// <param name="objectStorage">Armazenamento de objetos MinIO/S3.</param>
/// <param name="durationCalculator">Estimador puro de duração MP3.</param>
/// <param name="settings">Configurações de síntese para metadados de voz/modelo.</param>
/// <param name="timeProvider">Provedor de relógio UTC.</param>
public sealed class UploadFreeVoiceSampleCommand(
  IAudioTrackRepository trackRepository,
  IAudioObjectStorage objectStorage,
  IMp3DurationCalculator durationCalculator,
  IAudioSynthesisSettings settings,
  TimeProvider timeProvider)
{
  /// <summary>
  /// Envia os bytes do arquivo MP3 da amostra gratuita para o MinIO e registra/atualiza a faixa <see cref="AudioTrackScope.FreeSample"/>.
  /// </summary>
  /// <param name="mp3Bytes">Conteúdo binário do arquivo MP3.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com metadados da amostra publicada ou erro tipado.</returns>
  public async Task<Result<UploadFreeVoiceSampleResultDto>> ExecuteAsync(
    byte[] mp3Bytes,
    CancellationToken cancellationToken = default)
  {
    if (mp3Bytes is null || mp3Bytes.Length == 0)
    {
      return Result.Failure<UploadFreeVoiceSampleResultDto>(AudioErrors.InvalidSampleFile);
    }

    var contentHash = Convert.ToHexString(SHA256.HashData(mp3Bytes)).ToLowerInvariant();
    var voiceId = string.IsNullOrWhiteSpace(settings.VoiceId) ? "sample" : settings.VoiceId.Trim();
    var modelId = string.IsNullOrWhiteSpace(settings.ModelId) ? AudioModule.DefaultModelId : settings.ModelId.Trim();
    var normalizerVersion = LiturgicalTextNormalizer.CurrentVersion;
    var objectKey = $"samples/default/{contentHash[..16]}.mp3";

    await using (var stream = new MemoryStream(mp3Bytes, writable: false))
    {
      var uploadResult = await objectStorage.UploadAsync(
        objectKey,
        stream,
        AudioTrack.DefaultMimeType,
        cancellationToken);

      if (uploadResult.IsFailure)
      {
        return Result.Failure<UploadFreeVoiceSampleResultDto>(uploadResult.Error);
      }
    }

    var durationSeconds = durationCalculator.EstimateDurationSeconds(mp3Bytes);
    var nowUtc = timeProvider.GetUtcNow();
    var cacheKey = new AudioCacheKey(
      GetFreeVoiceSampleQuery.DefaultSampleResourceKey,
      contentHash,
      voiceId,
      modelId,
      normalizerVersion);

    var existing = await trackRepository.GetByCacheKeyAsync(cacheKey, cancellationToken);
    AudioTrack track;

    if (existing is null)
    {
      var createResult = AudioTrack.CreateGenerating(
        scope: AudioTrackScope.FreeSample,
        resourceKey: GetFreeVoiceSampleQuery.DefaultSampleResourceKey,
        contentHash: contentHash,
        voiceId: voiceId,
        modelId: modelId,
        normalizerVersion: normalizerVersion,
        objectKey: objectKey,
        characterCount: 0,
        nowUtc: nowUtc);

      if (createResult.IsFailure)
      {
        return Result.Failure<UploadFreeVoiceSampleResultDto>(createResult.Error);
      }

      track = createResult.Value;
      var readyResult = track.MarkReady(objectKey, durationSeconds, mp3Bytes.LongLength, nowUtc);
      if (readyResult.IsFailure)
      {
        return Result.Failure<UploadFreeVoiceSampleResultDto>(readyResult.Error);
      }

      await trackRepository.AddAsync(track, cancellationToken);
    }
    else
    {
      track = existing;
      var readyResult = track.MarkReady(objectKey, durationSeconds, mp3Bytes.LongLength, nowUtc);
      if (readyResult.IsFailure)
      {
        return Result.Failure<UploadFreeVoiceSampleResultDto>(readyResult.Error);
      }

      await trackRepository.UpdateAsync(track, cancellationToken);
    }

    return Result.Success(
      new UploadFreeVoiceSampleResultDto(
        TrackId: track.Id,
        ObjectKey: track.ObjectKey,
        DurationSeconds: track.DurationSeconds,
        FileSizeBytes: track.FileSizeBytes));
  }
}
