using Liturg.Modules.Bible.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Modules.Bible.Infrastructure;

/// <summary>
/// Extensões de composição de infraestrutura do módulo <c>Bible</c> no <c>Liturg.ApiHost</c>.
/// </summary>
public static class BibleInfrastructureServiceCollectionExtensions
{
  /// <summary>
  /// Registra os serviços de infraestrutura e aplicação do módulo <c>Bible</c>.
  /// </summary>
  /// <param name="services">Coleção de serviços do host.</param>
  /// <param name="configuration">Configuração da aplicação.</param>
  /// <returns>A própria instância de <see cref="IServiceCollection"/> para encadeamento.</returns>
  public static IServiceCollection AddBibleInfrastructure(
    this IServiceCollection services,
    IConfiguration configuration)
  {
    ArgumentNullException.ThrowIfNull(services);
    ArgumentNullException.ThrowIfNull(configuration);

    services.AddBibleApplication();
    return services;
  }
}
