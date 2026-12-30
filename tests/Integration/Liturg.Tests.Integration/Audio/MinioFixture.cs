using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace Liturg.Tests.Integration.Audio;

/// <summary>
/// Container efêmero MinIO S3 para testes de integração de armazenamento e Presigned URLs (ADR-0056).
/// </summary>
public sealed class MinioFixture : IAsyncLifetime
{
  private const int MinioApiPort = 9000;
  private IContainer? _container;

  /// <summary>
  /// Endpoint HTTP do container MinIO em execução.
  /// </summary>
  public string Endpoint => _container is not null
    ? $"http://{_container.Hostname}:{_container.GetMappedPublicPort(MinioApiPort)}"
    : throw new InvalidOperationException("Container MinIO ainda não iniciou.");

  /// <summary>
  /// Access Key configurada no container MinIO.
  /// </summary>
  public string AccessKey => "liturg-test-access";

  /// <summary>
  /// Secret Key configurada no container MinIO.
  /// </summary>
  public string SecretKey => "liturg-test-secret-123";

  /// <inheritdoc />
  public async Task InitializeAsync()
  {
    _container = new ContainerBuilder("cgr.dev/chainguard/minio:latest")
      .WithEnvironment("MINIO_ROOT_USER", AccessKey)
      .WithEnvironment("MINIO_ROOT_PASSWORD", SecretKey)
      .WithCommand("server", "/tmp/data")
      .WithPortBinding(MinioApiPort, assignRandomHostPort: true)
      .WithWaitStrategy(Wait.ForUnixContainer()
        .UntilHttpRequestIsSucceeded(r => r.ForPort(MinioApiPort).ForPath("/minio/health/live")))
      .Build();

    await _container.StartAsync();
  }

  /// <inheritdoc />
  public async Task DisposeAsync()
  {
    if (_container is not null)
    {
      await _container.DisposeAsync();
    }
  }
}
