using Liturg.Modules.Audio.Application.Contracts;
using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Audio.Domain.Contracts;
using Liturg.SharedKernel;

namespace Liturg.Modules.Audio.Application.Queries;

/// <summary>
/// Caso de uso de consulta que retorna a URL assinada da amostra fixa gratuita (~15s) para conversão no paywall (ADR-0056).
/// </summary>
/// <param name="trackRepository">Repositório de metadados de faixas.</param>
/// <param name="objectStorage">Armazenamento de objetos MinIO/S3.</param>
public sealed class GetFreeVoiceSampleQuery(
  IAudioTrackRepository trackRepository,
  IAudioObjectStorage objectStorage)
{
  /// <summary>
  /// Chave canônica fixa utilizada para a amostra gratuita de voz.
  /// </summary>
  public const string DefaultSampleResourceKey = "sample:default";

  /// <summary>
  /// Título padrão exibido para a amostra gratuita no player/paywall.
  /// </summary>
  public const string DefaultSampleTitle = "Amostra de narração LITURG";

  private static readonly TimeSpan SamplePresignedUrlTtl = TimeSpan.FromMinutes(60);

  /// <summary>
  /// Obtém metadados e Presigned GET URL da amostra fixa gratuita pronta no catálogo.
  /// </summary>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com os dados da amostra ou <see cref="AudioErrors.FreeSampleNotConfigured"/>.</returns>
  public async Task<Result<FreeVoiceSampleDto>> ExecuteAsync(CancellationToken cancellationToken = default)
  {
    var sampleTrack = await trackRepository.GetLatestReadyByResourceKeyAsync(
      DefaultSampleResourceKey,
      cancellationToken);

    if (sampleTrack is null)
    {
      return Result.Failure<FreeVoiceSampleDto>(AudioErrors.FreeSampleNotConfigured);
    }

    var presignedResult = await objectStorage.GetPresignedReadUrlAsync(
      sampleTrack.ObjectKey,
      SamplePresignedUrlTtl,
      cancellationToken);

    if (presignedResult.IsFailure)
    {
      return Result.Failure<FreeVoiceSampleDto>(presignedResult.Error);
    }

    return Result.Success(
      new FreeVoiceSampleDto(
        TrackId: sampleTrack.Id,
        Title: DefaultSampleTitle,
        AudioUrl: presignedResult.Value.Url,
        ExpiresAtUtc: presignedResult.Value.ExpiresAtUtc,
        DurationSeconds: sampleTrack.DurationSeconds,
        FileSizeBytes: sampleTrack.FileSizeBytes,
        MimeType: sampleTrack.MimeType));
  }
}
