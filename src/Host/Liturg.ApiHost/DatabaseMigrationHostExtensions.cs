using Liturg.Modules.Account.Infrastructure.Persistence;
using Liturg.Modules.Assistant.Infrastructure.Persistence;
using Liturg.Modules.Liturgy.Infrastructure.Persistence;
using Liturg.Modules.Prayers.Infrastructure.Persistence;
using Liturg.Modules.Rosary.Infrastructure.Persistence;
using Liturg.Modules.Subscriptions.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Liturg.ApiHost;

/// <summary>
/// Aplica migrações dos módulos persistentes na subida do host.
/// </summary>
public static class DatabaseMigrationHostExtensions
{
  /// <summary>
  /// Executa <see cref="RelationalDatabaseFacadeExtensions.MigrateAsync(Microsoft.EntityFrameworkCore.Infrastructure.DatabaseFacade, CancellationToken)"/> para Liturgy, Rosary, Prayers, Account, Subscriptions e Assistant.
  /// </summary>
  /// <param name="app">Aplicação ASP.NET Core configurada.</param>
  public static async Task ApplyModuleMigrationsAsync(this WebApplication app)
  {
    await using var scope = app.Services.CreateAsyncScope();
    var liturgy = scope.ServiceProvider.GetRequiredService<LiturgyDbContext>();
    var rosary = scope.ServiceProvider.GetRequiredService<RosaryDbContext>();
    var prayers = scope.ServiceProvider.GetRequiredService<PrayersDbContext>();
    var account = scope.ServiceProvider.GetRequiredService<AccountDbContext>();
    var subscriptions = scope.ServiceProvider.GetRequiredService<SubscriptionsDbContext>();
    var assistant = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();

    await liturgy.Database.MigrateAsync();
    await rosary.Database.MigrateAsync();
    await prayers.Database.MigrateAsync();
    await account.Database.MigrateAsync();
    await subscriptions.Database.MigrateAsync();
    await assistant.Database.MigrateAsync();
  }
}
