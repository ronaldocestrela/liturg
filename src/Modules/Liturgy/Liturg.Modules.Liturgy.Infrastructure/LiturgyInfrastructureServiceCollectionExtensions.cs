using Liturg.Modules.Liturgy.Application;
using Liturg.Modules.Liturgy.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Modules.Liturgy.Infrastructure;

/// <summary>
/// Registro de serviços do módulo Liturgy na composição raiz.
/// </summary>
public static class LiturgyInfrastructureServiceCollectionExtensions
{
  /// <summary>
  /// Adiciona repositório, cache, cliente HTTP e caso de uso da liturgia.
  /// </summary>
  public static IServiceCollection AddLiturgyInfrastructure(this IServiceCollection services)
  {
    services.AddSingleton<ILiturgyRepository, EmbeddedLiturgyRepository>();
    services.AddSingleton<ILiturgyDayCache, MemoryLiturgyCache>();
    services.AddScoped<GetLiturgyByDate>();

    services.AddHttpClient<ILiveLiturgyGateway, LiturgyApiClient>(client =>
      {
        client.BaseAddress = new Uri("https://liturgia.up.railway.app/");
        client.Timeout = TimeSpan.FromSeconds(6);
      })
      .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
      {
        ConnectTimeout = TimeSpan.FromSeconds(6)
      });

    return services;
  }
}