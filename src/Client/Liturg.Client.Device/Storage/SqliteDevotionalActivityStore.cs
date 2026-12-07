using System.Text.Json;
using Liturg.Client.Shared.Abstractions;
using Microsoft.Data.Sqlite;

namespace Liturg.Client.Device.Storage;

/// <summary>
/// Persistência local em SQLite do histórico append-only de atividades devocionais.
/// </summary>
public sealed class SqliteDevotionalActivityStore(LiturgSqliteDatabase database) : IDevotionalActivityStore
{
  private List<LocalDevotionalActivity> _entries = [];
  private long _version;

  /// <inheritdoc />
  public long Version => _version;

  /// <inheritdoc />
  public IReadOnlyList<LocalDevotionalActivity> Entries => _entries;

  /// <inheritdoc />
  public async Task LoadAsync()
  {
    await using var connection = database.OpenConnection();
    await using var command = connection.CreateCommand();
    command.CommandText = "SELECT version, entries_json FROM devotional_activity_state WHERE id = 1";
    await using var reader = await command.ExecuteReaderAsync();
    if (!await reader.ReadAsync())
    {
      await EnsureRowAsync(connection);
      return;
    }

    _version = reader.GetInt64(0);
    var json = reader.GetString(1);
    _entries = Normalize(JsonSerializer.Deserialize<List<LocalDevotionalActivity>>(json) ?? []);
  }

  /// <inheritdoc />
  public async Task AddAsync(LocalDevotionalActivity entry)
  {
    await LoadAsync();
    if (_entries.Any(e => e.Id == entry.Id))
    {
      return;
    }

    _entries.Add(entry);
    _entries = Normalize(_entries);
    await SaveAsync();
  }

  /// <inheritdoc />
  public async Task MergeRemoteAsync(long version, IReadOnlyList<LocalDevotionalActivity> remoteEntries)
  {
    await LoadAsync();
    var merged = new Dictionary<Guid, LocalDevotionalActivity>();
    foreach (var entry in _entries)
    {
      merged[entry.Id] = entry;
    }

    foreach (var entry in remoteEntries)
    {
      merged[entry.Id] = entry;
    }

    _version = Math.Max(_version, version);
    _entries = Normalize(merged.Values);
    await SaveAsync();
  }

  private async Task SaveAsync()
  {
    await using var connection = database.OpenConnection();
    await EnsureRowAsync(connection);
    await using var command = connection.CreateCommand();
    command.CommandText = """
      UPDATE devotional_activity_state
      SET version = $version, entries_json = $json
      WHERE id = 1
      """;
    command.Parameters.AddWithValue("$version", _version);
    command.Parameters.AddWithValue("$json", JsonSerializer.Serialize(_entries));
    await command.ExecuteNonQueryAsync();
  }

  private static async Task EnsureRowAsync(SqliteConnection connection)
  {
    await using var command = connection.CreateCommand();
    command.CommandText = """
      INSERT INTO devotional_activity_state (id, version, entries_json)
      SELECT 1, 0, '[]'
      WHERE NOT EXISTS (SELECT 1 FROM devotional_activity_state WHERE id = 1)
      """;
    await command.ExecuteNonQueryAsync();
  }

  private static List<LocalDevotionalActivity> Normalize(IEnumerable<LocalDevotionalActivity> items) =>
    items
      .GroupBy(e => e.Id)
      .Select(g => g.First())
      .OrderBy(e => e.CompletedAtUtc)
      .ToList();
}
