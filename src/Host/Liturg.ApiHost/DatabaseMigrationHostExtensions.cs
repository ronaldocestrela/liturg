using Liturg.Modules.Account.Infrastructure.Persistence;
using Liturg.Modules.Liturgy.Infrastructure.Persistence;
using Liturg.Modules.Prayers.Infrastructure.Persistence;
using Liturg.Modules.Rosary.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Liturg.ApiHost;

/// <summary>
/// Aplica migrações dos três módulos na subida do host.
/// </summary>
public static class DatabaseMigrationHostExtensions
{
  /// <summary>
  /// Executa <see cref="RelationalDatabaseFacadeExtensions.MigrateAsync(Microsoft.EntityFrameworkCore.Infrastructure.DatabaseFacade, CancellationToken)"/> para Liturgy, Rosary, Prayers e Account.
  /// </summary>
  /// <param name="app">Aplicação ASP.NET Core configurada.</param>
  public static async Task ApplyModuleMigrationsAsync(this WebApplication app)
  {
    await using var scope = app.Services.CreateAsyncScope();
    var liturgy = scope.ServiceProvider.GetRequiredService<LiturgyDbContext>();
    var rosary = scope.ServiceProvider.GetRequiredService<RosaryDbContext>();
    var prayers = scope.ServiceProvider.GetRequiredService<PrayersDbContext>();
    var account = scope.ServiceProvider.GetRequiredService<AccountDbContext>();

    await liturgy.Database.MigrateAsync();
    await rosary.Database.MigrateAsync();
    await prayers.Database.MigrateAsync();
    await account.Database.MigrateAsync();
  }
}