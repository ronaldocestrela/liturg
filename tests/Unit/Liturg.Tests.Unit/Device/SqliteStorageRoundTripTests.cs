using Liturg.Client.Device.Storage;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Liturg.Modules.Rosary.Domain;
using Liturg.UI.Razor.Theme;

namespace Liturg.Tests.Unit.Device;

/// <summary>
/// Persistência SQLite reabre com os mesmos dados.
/// </summary>
public sealed class SqliteStorageRoundTripTests
{
  /// <summary>
  /// Preferências, progresso do terço e cache de liturgia sobrevivem a nova conexão.
  /// </summary>
  [Fact]
  public async Task Sqlite_store_round_trips_preferences_progress_and_liturgy()
  {
    var path = Path.Combine(Path.GetTempPath(), $"liturg-test-{Guid.NewGuid():N}.db");
    try
    {
      var database = new LiturgSqliteDatabase(path);
      var preferences = new SqliteUserPreferencesStore(database);
      await preferences.SaveAsync(1.15m, LiturgAppearance.Vigilia, hapticsEnabled: true);
      await preferences.LoadAsync();
      Assert.Equal(1.15m, preferences.ReadingScale);
      Assert.Equal(LiturgAppearance.Vigilia, preferences.Appearance);
      Assert.True(preferences.HapticsEnabled);

      var progressStore = new SqliteRosaryProgressStore(database);
      var progress = RosaryProgress.Start(RosaryKind.SantoTerco, MysterySetId.Gloriosos).Advance(73);
      await progressStore.SaveAsync(progress);
      var loaded = await progressStore.LoadAsync(RosaryKind.SantoTerco, MysterySetId.Gloriosos);
      Assert.Equal(progress.StepIndex, loaded.StepIndex);

      var liturgyCache = new SqliteLiturgyDayCache(database);
      var json = new LiturgyDayJson(
        "2026-06-07",
        "7 de junho",
        "Domingo",
        "Domingo",
        new LiturgyColorJson("Verde", "#2A6647"),
        new LiturgyReadingJson("Gn", "T", "T"),
        new LiturgyPsalmJson("Sl", "R", "S"),
        null,
        new LiturgyReadingJson("Jo", "Ev", "E"),
        new LiturgyPrayersJson("", "C", "", "", ""),
        "",
        "AoVivo");
      await liturgyCache.SaveLiveAsync(json, CancellationToken.None);

      var database2 = new LiturgSqliteDatabase(path);
      var liturgyCache2 = new SqliteLiturgyDayCache(database2);
      var cached = await liturgyCache2.TryGetLiveAsync(new DateOnly(2026, 6, 7), CancellationToken.None);
      Assert.NotNull(cached);
      Assert.Equal("AoVivo", cached!.Origin);

      var completionId = Guid.NewGuid();
      var completionStore = new SqliteRosaryCompletionStore(database);
      await completionStore.AddAsync(new LocalRosaryCompletion(
        completionId,
        "SANTO_TERCO",
        "GOZOSOS",
        new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero)));

      var completionStore2 = new SqliteRosaryCompletionStore(database2);
      await completionStore2.LoadAsync();
      Assert.Single(completionStore2.Entries);
      Assert.Equal(completionId, completionStore2.Entries[0].Id);

      var celebrationStore = new SqliteAchievementCelebrationStore(database);
      await celebrationStore.MarkCelebratedAsync(["primeiro-terco", "tesouro-oracoes"]);

      var celebrationStore2 = new SqliteAchievementCelebrationStore(database2);
      await celebrationStore2.LoadAsync();
      Assert.Contains("primeiro-terco", celebrationStore2.CelebratedIds);
      Assert.Contains("tesouro-oracoes", celebrationStore2.CelebratedIds);
    }
    finally
    {
      if (File.Exists(path))
      {
        File.Delete(path);
      }
    }
  }
}