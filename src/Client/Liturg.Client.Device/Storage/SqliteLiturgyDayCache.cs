using System.Text.Json;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Microsoft.Data.Sqlite;

namespace Liturg.Client.Device.Storage;

/// <summary>
/// Cache SQLite da liturgia ao vivo já exibida.
/// </summary>
public sealed class SqliteLiturgyDayCache(LiturgSqliteDatabase database) : ILiturgyDayCache
{
  private static readonly JsonSerializerOptions JsonOptions = new()
  {
    PropertyNameCaseInsensitive = true
  };

  /// <inheritdoc />
  public async Task<LiturgyDayJson?> TryGetLiveAsync(DateOnly date, CancellationToken cancellationToken)
  {
    await using var connection = database.OpenConnection();
    await using var command = connection.CreateCommand();
    command.CommandText = """
      SELECT json FROM liturgy_day_cache
      WHERE date_key = $date AND origin = 'AoVivo'
      """;
    command.Parameters.AddWithValue("$date", date.ToString("yyyy-MM-dd"));
    var scalar = await command.ExecuteScalarAsync(cancellationToken);
    if (scalar is not string json || string.IsNullOrWhiteSpace(json))
    {
      return null;
    }

    return JsonSerializer.Deserialize<LiturgyDayJson>(json, JsonOptions);
  }

  /// <inheritdoc />
  public async Task SaveLiveAsync(LiturgyDayJson json, CancellationToken cancellationToken)
  {
    var serialized = JsonSerializer.Serialize(json, JsonOptions);
    await using var connection = database.OpenConnection();
    await using var command = connection.CreateCommand();
    command.CommandText = """
      INSERT INTO liturgy_day_cache (date_key, origin, json)
      VALUES ($date, 'AoVivo', $json)
      ON CONFLICT(date_key) DO UPDATE SET origin = excluded.origin, json = excluded.json
      """;
    command.Parameters.AddWithValue("$date", json.DateKey);
    command.Parameters.AddWithValue("$json", serialized);
    await command.ExecuteNonQueryAsync(cancellationToken);
  }
}