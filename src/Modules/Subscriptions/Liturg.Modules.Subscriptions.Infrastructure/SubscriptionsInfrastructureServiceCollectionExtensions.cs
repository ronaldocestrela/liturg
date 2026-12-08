using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Modules.Subscriptions.Infrastructure;

/// <summary>
/// Composição de serviços de infraestrutura e aplicação do módulo Subscriptions.
/// </summary>
public static class SubscriptionsInfrastructureServiceCollectionExtensions
{
  /// <summary>
  /// Registra os serviços do módulo de assinaturas no container de injeção de dependências.
  /// </summary>
  /// <param name="services">Coleção de serviços do host.</param>
  /// <param name="configuration">Configuração da aplicação.</param>
  /// <returns>A própria instância de <see cref="IServiceCollection"/> para encadeamento.</returns>
  public static IServiceCollection AddSubscriptionsInfrastructure(
    this IServiceCollection services,
    IConfiguration configuration)
  {
    ArgumentNullException.ThrowIfNull(services);
    ArgumentNullException.ThrowIfNull(configuration);

    return services;
  }
}
