using Liturg.Modules.Account.Infrastructure.Persistence;
using Liturg.Modules.Assistant.Infrastructure.Persistence;
using Liturg.Modules.Audio.Infrastructure.Persistence;
using Liturg.Modules.Backoffice.Infrastructure.Persistence;
using Liturg.Modules.Bible.Infrastructure.Persistence;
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
  /// Executa <see cref="RelationalDatabaseFacadeExtensions.MigrateAsync(Microsoft.EntityFrameworkCore.Infrastructure.DatabaseFacade, CancellationToken)"/> para Liturgy, Rosary, Prayers, Account, Subscriptions, Assistant, Backoffice, Bible e Audio,
  /// respeitando a flag <c>Database:AutoMigrateOnStartup</c> (padrão <c>true</c>) para permitir migrations pré-deploy em produção (ADR-0040).
  /// </summary>
  /// <param name="app">Aplicação ASP.NET Core configurada.</param>
  public static async Task ApplyModuleMigrationsAsync(this WebApplication app)
  {
    if (!app.Configuration.GetValue("Database:AutoMigrateOnStartup", true))
    {
      return;
    }

    await using var scope = app.Services.CreateAsyncScope();
    var liturgy = scope.ServiceProvider.GetRequiredService<LiturgyDbContext>();
    var rosary = scope.ServiceProvider.GetRequiredService<RosaryDbContext>();
    var prayers = scope.ServiceProvider.GetRequiredService<PrayersDbContext>();
    var account = scope.ServiceProvider.GetRequiredService<AccountDbContext>();
    var subscriptions = scope.ServiceProvider.GetRequiredService<SubscriptionsDbContext>();
    var assistant = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
    var backoffice = scope.ServiceProvider.GetRequiredService<BackofficeDbContext>();
    var bible = scope.ServiceProvider.GetRequiredService<BibleDbContext>();
    var audio = scope.ServiceProvider.GetRequiredService<AudioDbContext>();

    await liturgy.Database.MigrateAsync();
    await rosary.Database.MigrateAsync();
    await prayers.Database.MigrateAsync();
    await account.Database.MigrateAsync();
    await subscriptions.Database.MigrateAsync();
    await assistant.Database.MigrateAsync();
    await backoffice.Database.MigrateAsync();
    await bible.Database.MigrateAsync();
    await audio.Database.MigrateAsync();
  }
}
