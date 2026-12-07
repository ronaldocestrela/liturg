using System.Text.Json;
using Liturg.Client.Shared.Abstractions;
using Microsoft.Data.Sqlite;

namespace Liturg.Client.Device.Storage;

/// <summary>
/// Persistência local em SQLite do histórico append-only de conclusões de terço.
/// </summary>
public sealed class SqliteRosaryCompletionStore(LiturgSqliteDatabase database) : IRosaryCompletionStore
{
  private List<LocalRosaryCompletion> _entries = [];
  private long _version;

  /// <inheritdoc />
  public long Version => _version;

  /// <inheritdoc />
  public IReadOnlyList<LocalRosaryCompletion> Entries => _entries;

  /// <inheritdoc />
  public async Task LoadAsync()
  {
    await using var connection = database.OpenConnection();
    await using var command = connection.CreateCommand();
    command.CommandText = "SELECT version, entries_json FROM rosary_completion_state WHERE id = 1";
    await using var reader = await command.ExecuteReaderAsync();
    if (!await reader.ReadAsync())
    {
      await EnsureRowAsync(connection);
      return;
    }

    _version = reader.GetInt64(0);
    var json = reader.GetString(1);
    _entries = Normalize(JsonSerializer.Deserialize<List<LocalRosaryCompletion>>(json) ?? []);
  }

  /// <inheritdoc />
  public async Task AddAsync(LocalRosaryCompletion entry)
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
  public async Task MergeRemoteAsync(long version, IReadOnlyList<LocalRosaryCompletion> remoteEntries)
  {
    await LoadAsync();
    var merged = new Dictionary<Guid, LocalRosaryCompletion>();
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
      UPDATE rosary_completion_state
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
      INSERT INTO rosary_completion_state (id, version, entries_json)
      SELECT 1, 0, '[]'
      WHERE NOT EXISTS (SELECT 1 FROM rosary_completion_state WHERE id = 1)
      """;
    await command.ExecuteNonQueryAsync();
  }

  private static List<LocalRosaryCompletion> Normalize(IEnumerable<LocalRosaryCompletion> items) =>
    items
      .GroupBy(e => e.Id)
      .Select(g => g.First())
      .OrderBy(e => e.CompletedAtUtc)
      .ToList();
}
