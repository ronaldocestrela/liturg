using Liturg.SharedKernel;

namespace Liturg.Modules.Audio.Domain.Contracts;

/// <summary>
/// URL assinada temporária emitida pelo armazenamento S3/MinIO para leitura direta pelo cliente (ADR-0056).
/// </summary>
/// <param name="Url">URL absoluta assinada (SigV4) para requisição <c>GET</c>/<c>HEAD</c> com suporte a <c>Range</c>.</param>
/// <param name="ExpiresAtUtc">Instante UTC de expiração da assinatura.</param>
public sealed record PresignedAudioUrl(string Url, DateTimeOffset ExpiresAtUtc);

/// <summary>
/// Contrato de armazenamento de objetos binários de áudio em bucket privado S3/MinIO (ADR-0056).
/// </summary>
public interface IAudioObjectStorage
{
  /// <summary>
  /// Envia um stream de áudio MP3 para a chave especificada no bucket privado.
  /// </summary>
  /// <param name="objectKey">Caminho relativo do objeto no bucket.</param>
  /// <param name="content">Stream de leitura do áudio.</param>
  /// <param name="contentType">MIME type do objeto (ex.: <c>audio/mpeg</c>).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result"/> indicando sucesso ou falha de armazenamento.</returns>
  Task<Result> UploadAsync(
    string objectKey,
    Stream content,
    string contentType,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Verifica se um objeto existe no bucket privado.
  /// </summary>
  /// <param name="objectKey">Caminho relativo do objeto no bucket.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> contendo <c>true</c> se o objeto existir.</returns>
  Task<Result<bool>> ExistsAsync(string objectKey, CancellationToken cancellationToken = default);

  /// <summary>
  /// Remove um objeto do bucket privado (operação idempotente quando ausente).
  /// </summary>
  /// <param name="objectKey">Caminho relativo do objeto no bucket.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result"/> indicando sucesso ou falha.</returns>
  Task<Result> DeleteAsync(string objectKey, CancellationToken cancellationToken = default);

  /// <summary>
  /// Emite uma Presigned GET URL de curta duração assinada para o endpoint público configurado.
  /// </summary>
  /// <param name="objectKey">Caminho relativo do objeto no bucket.</param>
  /// <param name="ttl">Validade opcional da URL (usa o padrão configurado quando omitida).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com a URL assinada e instante de expiração.</returns>
  Task<Result<PresignedAudioUrl>> GetPresignedReadUrlAsync(
    string objectKey,
    TimeSpan? ttl = null,
    CancellationToken cancellationToken = default);
}
