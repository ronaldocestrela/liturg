using Liturg.Modules.Rosary.Application;
using Liturg.Modules.Rosary.Domain;
using Liturg.Modules.Rosary.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Modules.Rosary.Infrastructure;

/// <summary>
/// Registro de serviços do módulo Rosary na composição raiz.
/// </summary>
public static class RosaryInfrastructureServiceCollectionExtensions
{
  /// <summary>
  /// Adiciona catálogo embutido, caso de uso e contexto de schema.
  /// </summary>
  public static IServiceCollection AddRosaryInfrastructure(
    this IServiceCollection services,
    IConfiguration configuration)
  {
    var connectionString = configuration.GetConnectionString("Liturg")
      ?? throw new InvalidOperationException("ConnectionStrings:Liturg é obrigatória.");

    services.AddDbContext<RosaryDbContext>(options =>
      options.UseSqlServer(
        connectionString,
        sql => sql.MigrationsAssembly(typeof(RosaryDbContext).Assembly.GetName().Name)));

    services.AddSingleton<IRosaryCatalog, EmbeddedRosaryCatalog>();
    services.AddScoped<GetMysteriesByDate>();
    services.AddScoped<GetRosaryScript>();
    return services;
  }
}