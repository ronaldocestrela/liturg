using Liturg.Modules.Audio.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Liturg.Modules.Audio.Infrastructure;

/// <summary>
/// Extensões de composição de infraestrutura do módulo <c>Audio</c> no <c>Liturg.ApiHost</c>.
/// </summary>
public static class AudioInfrastructureServiceCollectionExtensions
{
  /// <summary>
  /// Registra os serviços de infraestrutura e aplicação do módulo <c>Audio</c>.
  /// </summary>
  /// <param name="services">Coleção de serviços do host.</param>
  /// <param name="configuration">Configuração da aplicação.</param>
  /// <returns>A própria instância de <see cref="IServiceCollection"/> para encadeamento.</returns>
  public static IServiceCollection AddAudioInfrastructure(
    this IServiceCollection services,
    IConfiguration configuration)
  {
    ArgumentNullException.ThrowIfNull(services);
    ArgumentNullException.ThrowIfNull(configuration);

    services.TryAddSingleton(TimeProvider.System);
    services.AddAudioApplication();
    return services;
  }
}
