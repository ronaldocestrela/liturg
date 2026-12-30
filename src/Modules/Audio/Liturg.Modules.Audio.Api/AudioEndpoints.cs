using Microsoft.AspNetCore.Routing;

namespace Liturg.Modules.Audio.Api;

/// <summary>
/// Mapeamento das Minimal APIs do módulo <c>Audio</c> sob o prefixo <c>/api/v1/audio</c>.
/// </summary>
public static class AudioEndpoints
{
  /// <summary>
  /// Registra o ponto de extensão das rotas HTTP do módulo <c>Audio</c> no <c>Liturg.ApiHost</c>.
  /// </summary>
  /// <param name="endpoints">Construtor de rotas da aplicação.</param>
  /// <returns>O próprio <see cref="IEndpointRouteBuilder"/> para encadeamento.</returns>
  public static IEndpointRouteBuilder MapAudioEndpoints(this IEndpointRouteBuilder endpoints)
  {
    ArgumentNullException.ThrowIfNull(endpoints);
    return endpoints;
  }
}
