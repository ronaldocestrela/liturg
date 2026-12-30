using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Modules.Audio.Application;

/// <summary>
/// Extensões de registro de serviços da camada Application do módulo <c>Audio</c>.
/// </summary>
public static class AudioApplicationServiceCollectionExtensions
{
  /// <summary>
  /// Registra os casos de uso e handlers de aplicação do módulo <c>Audio</c>.
  /// </summary>
  /// <param name="services">Coleção de serviços do host.</param>
  /// <returns>A própria instância de <see cref="IServiceCollection"/> para encadeamento.</returns>
  public static IServiceCollection AddAudioApplication(this IServiceCollection services)
  {
    ArgumentNullException.ThrowIfNull(services);
    return services;
  }
}
