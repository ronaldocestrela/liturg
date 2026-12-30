using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Audio.Domain.Contracts;
using Liturg.Modules.Audio.Infrastructure.Options;
using Liturg.SharedKernel;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Liturg.Modules.Audio.Infrastructure.Storage;

/// <summary>
/// Adaptador S3-compatível para armazenamento de MP3s no MinIO com clientes separados para tráfego interno e assinatura SigV4 pública (ADR-0056).
/// </summary>
public sealed class MinioAudioObjectStorage : IAudioObjectStorage, IDisposable
{
  private readonly AudioMinioOptions _options;
  private readonly TimeProvider _timeProvider;
  private readonly ILogger<MinioAudioObjectStorage> _logger;
  private readonly AmazonS3Client? _internalClient;
  private readonly AmazonS3Client? _publicPresignerClient;
  private readonly Protocol _publicProtocol;

  /// <summary>
  /// Inicializa o adaptador MinIO/S3 a partir das opções configuradas em <c>Audio:Minio</c>.
  /// </summary>
  /// <param name="options">Opções de endpoint interno, endpoint público, credenciais e bucket.</param>
  /// <param name="timeProvider">Provedor de relógio UTC.</param>
  /// <param name="logger">Logger estruturado.</param>
  public MinioAudioObjectStorage(
    IOptions<AudioMinioOptions> options,
    TimeProvider timeProvider,
    ILogger<MinioAudioObjectStorage> logger)
  {
    ArgumentNullException.ThrowIfNull(options);
    _options = options.Value;
    _timeProvider = timeProvider;
    _logger = logger;

    if (!_options.IsConfigured)
    {
      _publicProtocol = Protocol.HTTPS;
      return;
    }

    var credentials = new BasicAWSCredentials(_options.AccessKey, _options.SecretKey);
    _internalClient = CreateS3Client(_options.InternalEndpoint, _options.Region, credentials);

    var effectivePublicEndpoint = string.IsNullOrWhiteSpace(_options.PublicEndpoint)
      ? _options.InternalEndpoint
      : _options.PublicEndpoint;

    _publicProtocol = Uri.TryCreate(effectivePublicEndpoint, UriKind.Absolute, out var publicUri)
      && string.Equals(publicUri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
      ? Protocol.HTTP
      : Protocol.HTTPS;

    _publicPresignerClient = string.Equals(
      effectivePublicEndpoint.TrimEnd('/'),
      _options.InternalEndpoint.TrimEnd('/'),
      StringComparison.OrdinalIgnoreCase)
      ? _internalClient
      : CreateS3Client(effectivePublicEndpoint, _options.Region, credentials);
  }

  /// <inheritdoc />
  public async Task<Result> UploadAsync(
    string objectKey,
    Stream content,
    string contentType,
    CancellationToken cancellationToken = default)
  {
    if (_internalClient is null)
    {
      return Result.Failure(AudioErrors.StorageNotConfigured);
    }

    if (string.IsNullOrWhiteSpace(objectKey))
    {
      return Result.Failure(AudioErrors.InvalidObjectKey);
    }

    ArgumentNullException.ThrowIfNull(content);

    var normalizedKey = objectKey.Trim().TrimStart('/');
    var effectiveContentType = string.IsNullOrWhiteSpace(contentType) ? "audio/mpeg" : contentType.Trim();

    try
    {
      await PutObjectCoreAsync(normalizedKey, content, effectiveContentType, cancellationToken);
      return Result.Success();
    }
    catch (AmazonS3Exception ex) when (string.Equals(ex.ErrorCode, "NoSuchBucket", StringComparison.OrdinalIgnoreCase))
    {
      try
      {
        await _internalClient.PutBucketAsync(new PutBucketRequest { BucketName = _options.BucketName }, cancellationToken);
        if (content.CanSeek)
        {
          content.Position = 0;
        }

        await PutObjectCoreAsync(normalizedKey, content, effectiveContentType, cancellationToken);
        return Result.Success();
      }
      catch (Exception retryEx)
      {
        _logger.LogError(retryEx, "Falha ao criar bucket ou enviar objeto {ObjectKey} ao MinIO.", normalizedKey);
        return Result.Failure(AudioErrors.StorageFailure(retryEx.Message));
      }
    }
    catch (Exception ex) when (ex is AmazonS3Exception or AmazonServiceException or HttpRequestException)
    {
      _logger.LogError(ex, "Falha ao enviar objeto {ObjectKey} ao MinIO.", normalizedKey);
      return Result.Failure(AudioErrors.StorageFailure(ex.Message));
    }
  }

  /// <inheritdoc />
  public async Task<Result<bool>> ExistsAsync(string objectKey, CancellationToken cancellationToken = default)
  {
    if (_internalClient is null)
    {
      return Result.Failure<bool>(AudioErrors.StorageNotConfigured);
    }

    if (string.IsNullOrWhiteSpace(objectKey))
    {
      return Result.Failure<bool>(AudioErrors.InvalidObjectKey);
    }

    var normalizedKey = objectKey.Trim().TrimStart('/');
    try
    {
      await _internalClient.GetObjectMetadataAsync(
        new GetObjectMetadataRequest
        {
          BucketName = _options.BucketName,
          Key = normalizedKey
        },
        cancellationToken);

      return Result.Success(true);
    }
    catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound
      || string.Equals(ex.ErrorCode, "NoSuchKey", StringComparison.OrdinalIgnoreCase)
      || string.Equals(ex.ErrorCode, "NoSuchBucket", StringComparison.OrdinalIgnoreCase))
    {
      return Result.Success(false);
    }
    catch (Exception ex) when (ex is AmazonS3Exception or AmazonServiceException or HttpRequestException)
    {
      _logger.LogError(ex, "Falha ao verificar existência do objeto {ObjectKey} no MinIO.", normalizedKey);
      return Result.Failure<bool>(AudioErrors.StorageFailure(ex.Message));
    }
  }

  /// <inheritdoc />
  public async Task<Result> DeleteAsync(string objectKey, CancellationToken cancellationToken = default)
  {
    if (_internalClient is null)
    {
      return Result.Failure(AudioErrors.StorageNotConfigured);
    }

    if (string.IsNullOrWhiteSpace(objectKey))
    {
      return Result.Failure(AudioErrors.InvalidObjectKey);
    }

    var normalizedKey = objectKey.Trim().TrimStart('/');
    try
    {
      await _internalClient.DeleteObjectAsync(
        new DeleteObjectRequest
        {
          BucketName = _options.BucketName,
          Key = normalizedKey
        },
        cancellationToken);

      return Result.Success();
    }
    catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound
      || string.Equals(ex.ErrorCode, "NoSuchKey", StringComparison.OrdinalIgnoreCase))
    {
      return Result.Success();
    }
    catch (Exception ex) when (ex is AmazonS3Exception or AmazonServiceException or HttpRequestException)
    {
      _logger.LogError(ex, "Falha ao remover objeto {ObjectKey} do MinIO.", normalizedKey);
      return Result.Failure(AudioErrors.StorageFailure(ex.Message));
    }
  }

  /// <inheritdoc />
  public async Task<Result<PresignedAudioUrl>> GetPresignedReadUrlAsync(
    string objectKey,
    TimeSpan? ttl = null,
    CancellationToken cancellationToken = default)
  {
    if (_publicPresignerClient is null)
    {
      return Result.Failure<PresignedAudioUrl>(AudioErrors.StorageNotConfigured);
    }

    if (string.IsNullOrWhiteSpace(objectKey))
    {
      return Result.Failure<PresignedAudioUrl>(AudioErrors.InvalidObjectKey);
    }

    var effectiveTtl = ttl is { TotalSeconds: > 0 }
      ? ttl.Value
      : TimeSpan.FromMinutes(Math.Max(1, _options.PresignedUrlTtlMinutes));

    var expiresAtUtc = _timeProvider.GetUtcNow().Add(effectiveTtl);
    var normalizedKey = objectKey.Trim().TrimStart('/');

    try
    {
      var request = new GetPreSignedUrlRequest
      {
        BucketName = _options.BucketName,
        Key = normalizedKey,
        Verb = HttpVerb.GET,
        Expires = expiresAtUtc.UtcDateTime,
        Protocol = _publicProtocol
      };

      var signedUrl = await _publicPresignerClient.GetPreSignedURLAsync(request);
      cancellationToken.ThrowIfCancellationRequested();

      return Result.Success(new PresignedAudioUrl(signedUrl, expiresAtUtc));
    }
    catch (Exception ex) when (ex is AmazonS3Exception or AmazonServiceException)
    {
      _logger.LogError(ex, "Falha ao emitir Presigned URL para {ObjectKey}.", normalizedKey);
      return Result.Failure<PresignedAudioUrl>(AudioErrors.StorageFailure(ex.Message));
    }
  }

  /// <inheritdoc />
  public void Dispose()
  {
    if (_publicPresignerClient is not null && !ReferenceEquals(_publicPresignerClient, _internalClient))
    {
      _publicPresignerClient.Dispose();
    }

    _internalClient?.Dispose();
  }

  private async Task PutObjectCoreAsync(
    string objectKey,
    Stream content,
    string contentType,
    CancellationToken cancellationToken)
  {
    var request = new PutObjectRequest
    {
      BucketName = _options.BucketName,
      Key = objectKey,
      InputStream = content,
      ContentType = contentType,
      AutoCloseStream = false
    };

    await _internalClient!.PutObjectAsync(request, cancellationToken);
  }

  private static AmazonS3Client CreateS3Client(string serviceUrl, string region, AWSCredentials credentials)
  {
    var config = new AmazonS3Config
    {
      ServiceURL = serviceUrl.TrimEnd('/'),
      ForcePathStyle = true,
      AuthenticationRegion = string.IsNullOrWhiteSpace(region) ? "us-east-1" : region.Trim(),
      UseHttp = serviceUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
    };

    return new AmazonS3Client(credentials, config);
  }
}
