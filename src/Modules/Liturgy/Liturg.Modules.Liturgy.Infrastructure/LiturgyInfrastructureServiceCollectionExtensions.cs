using Liturg.Modules.Liturgy.Application;
using Liturg.Modules.Liturgy.Domain;
using Liturg.Modules.Liturgy.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Modules.Liturgy.Infrastructure;

/// <summary>
/// Registro de serviços do módulo Liturgy na composição raiz.
/// </summary>
public static class LiturgyInfrastructureServiceCollectionExtensions
{
  /// <summary>
  /// Adiciona repositório, cache SQL, cliente HTTP e caso de uso da liturgia.
  /// </summary>
  public static IServiceCollection AddLiturgyInfrastructure(
    this IServiceCollection services,
    IConfiguration configuration)
  {
    var connectionString = configuration.GetConnectionString("Liturg")
      ?? throw new InvalidOperationException("ConnectionStrings:Liturg é obrigatória.");

    services.AddDbContext<LiturgyDbContext>(options =>
      options.UseSqlServer(
        connectionString,
        sql => sql.MigrationsAssembly(typeof(LiturgyDbContext).Assembly.GetName().Name)));

    services.AddSingleton<ILiturgyRepository, EmbeddedLiturgyRepository>();
    services.AddScoped<ILiturgyDayCache, SqlLiturgyDayCache>();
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