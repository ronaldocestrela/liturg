namespace Liturg.Client.Shared.Services;

/// <summary>
/// Wrapper dedicado de <see cref="HttpClient"/> sem cabeçalho <c>Authorization</c> para baixar arquivos MP3
/// diretamente das Presigned URLs do MinIO (enviar <c>Authorization</c> invalidaria a assinatura SigV4).
/// </summary>
public sealed class AudioDownloadHttpClient
{
  /// <summary>
  /// Timeout padrão para download completo de um arquivo MP3 de leitura ou capítulo bíblico (2 minutos).
  /// </summary>
  public static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(2);

  /// <summary>
  /// Inicializa o wrapper com o <see cref="HttpClient"/> dedicado a downloads de mídia.
  /// </summary>
  /// <param name="client">Instância de <see cref="HttpClient"/> sem handler de autenticação JWT.</param>
  public AudioDownloadHttpClient(HttpClient client)
  {
    Client = client ?? throw new ArgumentNullException(nameof(client));
  }

  /// <summary>
  /// Instância subjacente de <see cref="HttpClient"/>.
  /// </summary>
  public HttpClient Client { get; }
}
