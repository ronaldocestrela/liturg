using System.Net;
using System.Net.Http.Headers;
using Liturg.Modules.Audio.Infrastructure.Options;
using Liturg.Modules.Audio.Infrastructure.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Liturg.Tests.Integration.Audio;

/// <summary>
/// Testes de integração reais do <see cref="MinioAudioObjectStorage"/> contra container MinIO S3 (ADR-0056).
/// </summary>
public sealed class MinioAudioObjectStorageTests(MinioFixture minioFixture) : IClassFixture<MinioFixture>
{
  [Fact]
  public async Task Upload_exists_presigned_url_with_http_range_and_delete_succeed()
  {
    var options = Microsoft.Extensions.Options.Options.Create(new AudioMinioOptions
    {
      InternalEndpoint = minioFixture.Endpoint,
      PublicEndpoint = minioFixture.Endpoint,
      AccessKey = minioFixture.AccessKey,
      SecretKey = minioFixture.SecretKey,
      BucketName = "liturg-audio-it",
      PresignedUrlTtlMinutes = 10
    });

    using var storage = new MinioAudioObjectStorage(
      options,
      TimeProvider.System,
      NullLogger<MinioAudioObjectStorage>.Instance);

    var objectKey = $"bible/test-{Guid.NewGuid():N}.mp3";
    var payload = new byte[512];
    for (var i = 0; i < payload.Length; i++)
    {
      payload[i] = (byte)(i % 251);
    }

    var existsBefore = await storage.ExistsAsync(objectKey);
    Assert.True(existsBefore.IsSuccess);
    Assert.False(existsBefore.Value);

    await using (var stream = new MemoryStream(payload))
    {
      var upload = await storage.UploadAsync(objectKey, stream, "audio/mpeg");
      Assert.True(upload.IsSuccess, upload.IsFailure ? upload.Error.Message : string.Empty);
    }

    var existsAfter = await storage.ExistsAsync(objectKey);
    Assert.True(existsAfter.IsSuccess);
    Assert.True(existsAfter.Value);

    var presigned = await storage.GetPresignedReadUrlAsync(objectKey, TimeSpan.FromMinutes(5));
    Assert.True(presigned.IsSuccess);
    Assert.False(string.IsNullOrWhiteSpace(presigned.Value.Url));

    // Download direto via HttpClient anônimo (sem credenciais) validando HTTP Range (206 Partial Content).
    using var httpClient = new HttpClient();
    var fullBytes = await httpClient.GetByteArrayAsync(presigned.Value.Url);
    Assert.Equal(payload, fullBytes);

    using var rangeRequest = new HttpRequestMessage(HttpMethod.Get, presigned.Value.Url);
    rangeRequest.Headers.Range = new RangeHeaderValue(0, 63);
    using var rangeResponse = await httpClient.SendAsync(rangeRequest);
    Assert.Equal(HttpStatusCode.PartialContent, rangeResponse.StatusCode);
    var partialBytes = await rangeResponse.Content.ReadAsByteArrayAsync();
    Assert.Equal(64, partialBytes.Length);
    Assert.Equal(payload[..64], partialBytes);

    var delete = await storage.DeleteAsync(objectKey);
    Assert.True(delete.IsSuccess);

    var existsFinal = await storage.ExistsAsync(objectKey);
    Assert.True(existsFinal.IsSuccess);
    Assert.False(existsFinal.Value);
  }
}
