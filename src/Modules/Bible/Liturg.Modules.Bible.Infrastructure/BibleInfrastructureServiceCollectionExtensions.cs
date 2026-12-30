using Liturg.Modules.Bible.Application;
using Liturg.Modules.Bible.Domain;
using Liturg.Modules.Bible.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Liturg.Modules.Bible.Infrastructure;

/// <summary>
/// Extensões de composição de infraestrutura do módulo <c>Bible</c> no <c>Liturg.ApiHost</c>.
/// </summary>
public static class BibleInfrastructureServiceCollectionExtensions
{
  /// <summary>
  /// Registra os serviços de infraestrutura, persistência SQL Server (<c>bible</c>) e aplicação do módulo <c>Bible</c>.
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

    services.TryAddSingleton(TimeProvider.System);

    var connectionString = configuration.GetConnectionString("Liturg");
    if (!string.IsNullOrWhiteSpace(connectionString))
    {
      services.AddDbContext<BibleDbContext>(options =>
        options.UseSqlServer(
          connectionString,
          sql => sql.MigrationsAssembly(typeof(BibleDbContext).Assembly.GetName().Name)));
    }

    services.AddScoped<IBibleTextRepository, SqlBibleTextRepository>();
    services.AddScoped<IBibleIngestionRepository, SqlBibleIngestionRepository>();
    services.AddScoped<IBibleChallengeRepository, SqlBibleChallengeRepository>();
    services.AddBibleApplication();
    return services;
  }
}
