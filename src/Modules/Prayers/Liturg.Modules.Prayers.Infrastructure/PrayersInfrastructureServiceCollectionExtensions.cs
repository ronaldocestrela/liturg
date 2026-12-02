using Liturg.Modules.Prayers.Application;
using Liturg.Modules.Prayers.Domain;
using Liturg.Modules.Prayers.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Modules.Prayers.Infrastructure;

/// <summary>
/// Registro de serviços do módulo Prayers na composição raiz.
/// </summary>
public static class PrayersInfrastructureServiceCollectionExtensions
{
  /// <summary>
  /// Adiciona repositório embutido, casos de uso e contexto de schema.
  /// </summary>
  public static IServiceCollection AddPrayersInfrastructure(
    this IServiceCollection services,
    IConfiguration configuration)
  {
    var connectionString = configuration.GetConnectionString("Liturg")
      ?? throw new InvalidOperationException("ConnectionStrings:Liturg é obrigatória.");

    services.AddDbContext<PrayersDbContext>(options =>
      options.UseSqlServer(
        connectionString,
        sql => sql.MigrationsAssembly(typeof(PrayersDbContext).Assembly.GetName().Name)));

    services.AddSingleton<IPrayerRepository, EmbeddedPrayerRepository>();
    services.AddScoped<ListPrayers>();
    services.AddScoped<GetPrayerById>();
    return services;
  }
}