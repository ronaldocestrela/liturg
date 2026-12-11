namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Permite ajustar opções específicas de transporte em requisições SSE do Assistente
/// (como habilitar streaming no navegador em Blazor WebAssembly, conforme ADR-0035).
/// </summary>
public interface IAssistantStreamRequestConfigurator
{
  /// <summary>
  /// Aplica configurações específicas da plataforma na requisição HTTP de streaming.
  /// </summary>
  /// <param name="request">Requisição HTTP prestes a ser enviada.</param>
  void Configure(HttpRequestMessage request);
}

/// <summary>
/// Implementação padrão sem efeitos colaterais para hosts nativos (.NET MAUI) e testes unitários.
/// </summary>
public sealed class NullAssistantStreamRequestConfigurator : IAssistantStreamRequestConfigurator
{
  /// <inheritdoc />
  public void Configure(HttpRequestMessage request)
  {
    ArgumentNullException.ThrowIfNull(request);
  }
}

/// <summary>
/// Encapsula um <see cref="HttpClient"/> dedicado para conexões SSE de longa duração do Assistente,
/// preservando o timeout curto de 6 segundos do <see cref="HttpClient"/> usado no fallback offline da Liturgia (ADR-0039).
/// </summary>
public sealed class AssistantStreamHttpClient
{
  /// <summary>
  /// Inicializa o wrapper com o cliente HTTP dedicado para streaming.
  /// </summary>
  /// <param name="client">Instância de <see cref="HttpClient"/> configurada com timeout compatível com streaming.</param>
  public AssistantStreamHttpClient(HttpClient client)
  {
    Client = client ?? throw new ArgumentNullException(nameof(client));
  }

  /// <summary>
  /// Cliente HTTP subjacente utilizado exclusivamente pelo cliente do Assistente.
  /// </summary>
  public HttpClient Client { get; }
}
