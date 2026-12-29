using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Liturg.Modules.Bible.Api;

/// <summary>
/// Mapeamento das Minimal APIs do módulo <c>Bible</c> sob o prefixo <c>/api/v1/biblia</c>.
/// </summary>
public static class BibleEndpoints
{
  /// <summary>
  /// Mapeia o grupo de rotas do módulo <c>Bible</c> no pipeline de roteamento da API.
  /// </summary>
  /// <param name="endpoints">Construtor de rotas da aplicação.</param>
  /// <returns>O próprio <see cref="IEndpointRouteBuilder"/> para encadeamento.</returns>
  public static IEndpointRouteBuilder MapBibleEndpoints(this IEndpointRouteBuilder endpoints)
  {
    ArgumentNullException.ThrowIfNull(endpoints);

    _ = endpoints
      .MapGroup("/api/v1/biblia")
      .WithTags("Bíblia");

    return endpoints;
  }
}
