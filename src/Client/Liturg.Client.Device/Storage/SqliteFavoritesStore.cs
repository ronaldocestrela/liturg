using System.Text.Json;
using Liturg.Client.Shared.Abstractions;
using Microsoft.Data.Sqlite;

namespace Liturg.Client.Device.Storage;

/// <summary>
/// Favoritos locais no SQLite.
/// </summary>
public sealed class SqliteFavoritesStore(LiturgSqliteDatabase database) : IFavoritesStore
{
  private List<string> _ids = [];
  private long _version;
  private DateOnly? _milestoneReachedDate;

  /// <inheritdoc />
  public long Version => _version;

  /// <inheritdoc />
  public IReadOnlyList<string> PrayerIds => _ids;

  /// <inheritdoc />
  public DateOnly? MilestoneReachedDate => _milestoneReachedDate;

  /// <inheritdoc />
  public async Task LoadAsync()
  {
    await using var connection = database.OpenConnection();
    await using var command = connection.CreateCommand();
    command.CommandText = "SELECT version, prayer_ids_json FROM favorite_state WHERE id = 1";
    await using var reader = await command.ExecuteReaderAsync();
    if (!await reader.ReadAsync())
    {
      await EnsureRowAsync(connection);
      _milestoneReachedDate = await LoadMilestoneDateAsync(connection);
      return;
    }

    _version = reader.GetInt64(0);
    var json = reader.GetString(1);
    _ids = JsonSerializer.Deserialize<List<string>>(json) ?? [];
    _milestoneReachedDate = await LoadMilestoneDateAsync(connection);
    if (_ids.Count >= 3 && _milestoneReachedDate is null)
    {
      _milestoneReachedDate = DateOnly.FromDateTime(DateTime.Now);
      await SaveMilestoneDateAsync(connection, _milestoneReachedDate.Value);
    }
  }

  /// <inheritdoc />
  public bool IsFavorite(string prayerId) => _ids.Contains(prayerId, StringComparer.Ordinal);

  /// <inheritdoc />
  public async Task ToggleAsync(string prayerId)
  {
    await LoadAsync();
    if (_ids.Contains(prayerId, StringComparer.Ordinal))
    {
      _ids.Remove(prayerId);
    }
    else
    {
      _ids.Add(prayerId);
    }

    if (_ids.Count >= 3 && _milestoneReachedDate is null)
    {
      _milestoneReachedDate = DateOnly.FromDateTime(DateTime.Now);
    }

    await SaveAsync();
  }

  /// <inheritdoc />
  public async Task ApplyRemoteAsync(long version, IReadOnlyList<string> prayerIds)
  {
    _version = version;
    _ids = prayerIds.ToList();
    if (_ids.Count >= 3 && _milestoneReachedDate is null)
    {
      _milestoneReachedDate = DateOnly.FromDateTime(DateTime.Now);
    }

    await SaveAsync();
  }

  /// <inheritdoc />
  public async Task SetVersionAsync(long version)
  {
    _version = version;
    await SaveAsync();
  }

  private async Task SaveAsync()
  {
    await using var connection = database.OpenConnection();
    await EnsureRowAsync(connection);
    await using var command = connection.CreateCommand();
    command.CommandText = """
      UPDATE favorite_state
      SET version = $version, prayer_ids_json = $json
      WHERE id = 1
      """;
    command.Parameters.AddWithValue("$version", _version);
    command.Parameters.AddWithValue("$json", JsonSerializer.Serialize(_ids));
    await command.ExecuteNonQueryAsync();

    if (_milestoneReachedDate is { } date)
    {
      await SaveMilestoneDateAsync(connection, date);
    }
  }

  private static async Task<DateOnly?> LoadMilestoneDateAsync(SqliteConnection connection)
  {
    await using var command = connection.CreateCommand();
    command.CommandText = "SELECT reached_date FROM favorite_milestone WHERE id = 1";
    var raw = await command.ExecuteScalarAsync() as string;
    return DateOnly.TryParseExact(raw, "yyyy-MM-dd", out var parsed) ? parsed : null;
  }

  private static async Task SaveMilestoneDateAsync(SqliteConnection connection, DateOnly date)
  {
    await using var command = connection.CreateCommand();
    command.CommandText = """
      INSERT INTO favorite_milestone (id, reached_date)
      VALUES (1, $date)
      ON CONFLICT(id) DO UPDATE SET reached_date = $date
      """;
    command.Parameters.AddWithValue("$date", date.ToString("yyyy-MM-dd"));
    await command.ExecuteNonQueryAsync();
  }

  private static async Task EnsureRowAsync(SqliteConnection connection)
  {
    await using var command = connection.CreateCommand();
    command.CommandText = """
      INSERT INTO favorite_state (id, version, prayer_ids_json)
      SELECT 1, 0, '[]'
      WHERE NOT EXISTS (SELECT 1 FROM favorite_state WHERE id = 1)
      """;
    await command.ExecuteNonQueryAsync();
  }
}