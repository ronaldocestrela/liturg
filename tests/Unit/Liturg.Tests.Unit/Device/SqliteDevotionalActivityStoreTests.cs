using Liturg.Client.Device.Storage;
using Liturg.Client.Shared.Abstractions;
using Xunit;

namespace Liturg.Tests.Unit.Device;

/// <summary>
/// Testes unitários da persistência offline em SQLite para atividades devocionais.
/// </summary>
public sealed class SqliteDevotionalActivityStoreTests
{
  /// <summary>
  /// Persiste atividades localmente, ignora duplicatas por Id e mescla registros remotos preservando os locais.
  /// </summary>
  [Fact]
  public async Task Persiste_e_mescla_atividades_append_only_em_sqlite()
  {
    var dbPath = Path.Combine(Path.GetTempPath(), $"liturg-activities-{Guid.NewGuid():N}.db");
    try
    {
      var db = new LiturgSqliteDatabase(dbPath);
      var store = new SqliteDevotionalActivityStore(db);

      var localId = Guid.NewGuid();
      var localEntry = new LocalDevotionalActivity(
        localId,
        IDevotionalActivityStore.LiturgyKind,
        new DateOnly(2026, 12, 7),
        null,
        "Segunda-feira da 2ª Semana do Advento",
        new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero));

      await store.AddAsync(localEntry);
      await store.AddAsync(localEntry);

      IDevotionalActivityStore reloaded = new SqliteDevotionalActivityStore(db);
      await reloaded.LoadAsync();
      Assert.Single(reloaded.Entries);
      Assert.True(reloaded.HasLiturgyCompleted(new DateOnly(2026, 12, 7)));

      var remoteEntry = new LocalDevotionalActivity(
        Guid.NewGuid(),
        IDevotionalActivityStore.PrayerKind,
        new DateOnly(2026, 12, 7),
        "pai_nosso",
        "Pai Nosso",
        new DateTimeOffset(2026, 12, 7, 8, 30, 0, TimeSpan.Zero));

      await reloaded.MergeRemoteAsync(3, [remoteEntry]);
      Assert.Equal(3, reloaded.Version);
      Assert.Equal(2, reloaded.Entries.Count);
      Assert.True(reloaded.HasPrayerCompletedOn("pai_nosso", new DateOnly(2026, 12, 7)));
    }
    finally
    {
      if (File.Exists(dbPath))
      {
        File.Delete(dbPath);
      }
    }
  }
}
