using Liturg.Client.Shared.Abstractions;

namespace Liturg.Client.Device.Storage;

/// <summary>
/// Armazena no SQLite local os identificadores de conquistas já celebradas no aplicativo Mobile.
/// </summary>
public sealed class SqliteAchievementCelebrationStore(LiturgSqliteDatabase database) : IAchievementCelebrationStore
{
  private HashSet<string> _ids = new(StringComparer.OrdinalIgnoreCase);

  /// <inheritdoc />
  public IReadOnlySet<string> CelebratedIds => _ids;

  /// <inheritdoc />
  public async Task LoadAsync()
  {
    var loaded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    await using var connection = database.OpenConnection();
    await using var command = connection.CreateCommand();
    command.CommandText = "SELECT achievement_id FROM celebrated_achievements";
    await using var reader = await command.ExecuteReaderAsync();
    while (await reader.ReadAsync())
    {
      var id = reader.GetString(0);
      if (!string.IsNullOrWhiteSpace(id))
      {
        loaded.Add(id);
      }
    }

    _ids = loaded;
  }

  /// <inheritdoc />
  public async Task MarkCelebratedAsync(IEnumerable<string> achievementIds)
  {
    var pending = achievementIds
      .Where(id => !string.IsNullOrWhiteSpace(id))
      .Select(id => id.Trim())
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .ToList();

    if (pending.Count == 0)
    {
      return;
    }

    await using var connection = database.OpenConnection();
    foreach (var id in pending)
    {
      await using var command = connection.CreateCommand();
      command.CommandText = """
        INSERT OR IGNORE INTO celebrated_achievements (achievement_id)
        VALUES ($id)
        """;
      command.Parameters.AddWithValue("$id", id);
      await command.ExecuteNonQueryAsync();
      _ids.Add(id);
    }
  }
}
