using Microsoft.AspNetCore.Routing;

namespace Liturg.Modules.Subscriptions.Api;

/// <summary>
/// Endpoints Minimal API do módulo Subscriptions.
/// </summary>
public static class SubscriptionsEndpoints
{
  /// <summary>
  /// Registra as rotas do módulo de assinaturas e entitlements no host HTTP.
  /// </summary>
  /// <param name="endpoints">Construtor de rotas da aplicação.</param>
  /// <returns>O próprio <see cref="IEndpointRouteBuilder"/> para encadeamento.</returns>
  public static IEndpointRouteBuilder MapSubscriptionsEndpoints(this IEndpointRouteBuilder endpoints)
  {
    ArgumentNullException.ThrowIfNull(endpoints);

    return endpoints;
  }
}
