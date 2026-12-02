using Liturg.Modules.Rosary.Application;
using Liturg.Modules.Rosary.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Modules.Rosary.Infrastructure;

/// <summary>
/// Registro de serviços do módulo Rosary na composição raiz.
/// </summary>
public static class RosaryInfrastructureServiceCollectionExtensions
{
  /// <summary>
  /// Adiciona catálogo embutido e casos de uso do terço.
  /// </summary>
  public static IServiceCollection AddRosaryInfrastructure(this IServiceCollection services)
  {
    services.AddSingleton<IRosaryCatalog, EmbeddedRosaryCatalog>();
    services.AddScoped<GetMysteriesByDate>();
    services.AddScoped<GetRosaryScript>();
    return services;
  }
}