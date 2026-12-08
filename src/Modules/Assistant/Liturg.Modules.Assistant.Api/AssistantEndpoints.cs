using Microsoft.AspNetCore.Routing;

namespace Liturg.Modules.Assistant.Api;

/// <summary>
/// Endpoints Minimal API do módulo Assistant.
/// </summary>
public static class AssistantEndpoints
{
  /// <summary>
  /// Registra as rotas do módulo do assistente conversacional no host HTTP.
  /// </summary>
  /// <param name="endpoints">Construtor de rotas da aplicação.</param>
  /// <returns>O próprio <see cref="IEndpointRouteBuilder"/> para encadeamento.</returns>
  public static IEndpointRouteBuilder MapAssistantEndpoints(this IEndpointRouteBuilder endpoints)
  {
    ArgumentNullException.ThrowIfNull(endpoints);

    return endpoints;
  }
}
