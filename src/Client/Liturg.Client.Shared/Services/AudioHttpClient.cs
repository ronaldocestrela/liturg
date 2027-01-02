namespace Liturg.Client.Shared.Services;

/// <summary>
/// Wrapper dedicado de <see cref="HttpClient"/> com timeout estendido para o módulo <c>Audio</c>,
/// evitando que a 1ª síntese sob demanda de capítulos bíblicos seja abortada pelo timeout curto (6s) da Liturgia.
/// </summary>
public sealed class AudioHttpClient
{
  /// <summary>
  /// Timeout padrão recomendado para requisições de áudio TTS sob demanda (125 segundos).
  /// </summary>
  public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(125);

  /// <summary>
  /// Inicializa o wrapper com o <see cref="HttpClient"/> dedicado.
  /// </summary>
  /// <param name="client">Instância de <see cref="HttpClient"/> configurada para o módulo de áudio.</param>
  public AudioHttpClient(HttpClient client)
  {
    Client = client ?? throw new ArgumentNullException(nameof(client));
  }

  /// <summary>
  /// Instância subjacente de <see cref="HttpClient"/>.
  /// </summary>
  public HttpClient Client { get; }
}
