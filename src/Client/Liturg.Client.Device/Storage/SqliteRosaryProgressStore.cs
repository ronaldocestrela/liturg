using Liturg.Client.Shared.Abstractions;
using Liturg.Modules.Rosary.Domain;
using Microsoft.Data.Sqlite;

namespace Liturg.Client.Device.Storage;

/// <summary>
/// Progresso do terço em SQLite.
/// </summary>
public sealed class SqliteRosaryProgressStore(LiturgSqliteDatabase database) : IRosaryProgressStore
{
  /// <inheritdoc />
  public async Task<RosaryProgress> LoadAsync(RosaryKind kind, MysterySetId mysterySet)
  {
    await using var connection = database.OpenConnection();
    await using var command = connection.CreateCommand();
    command.CommandText = """
      SELECT mystery_set, step_index, is_completed
      FROM rosary_progress WHERE rosary_kind = $kind
      """;
    command.Parameters.AddWithValue("$kind", kind.ToString());
    await using var reader = await command.ExecuteReaderAsync();
    if (!await reader.ReadAsync())
    {
      return RosaryProgress.Start(kind, mysterySet);
    }

    var storedSet = Enum.Parse<MysterySetId>(reader.GetString(0));
    if (storedSet != mysterySet)
    {
      return RosaryProgress.Start(kind, mysterySet);
    }

    var index = reader.GetInt32(1);
    var completed = reader.GetInt64(2) != 0;
    return new RosaryProgress(kind, mysterySet, index, completed);
  }

  /// <inheritdoc />
  public async Task SaveAsync(RosaryProgress progress)
  {
    await using var connection = database.OpenConnection();
    await using var command = connection.CreateCommand();
    command.CommandText = """
      INSERT INTO rosary_progress (rosary_kind, mystery_set, step_index, is_completed)
      VALUES ($kind, $set, $index, $completed)
      ON CONFLICT(rosary_kind) DO UPDATE SET
        mystery_set = excluded.mystery_set,
        step_index = excluded.step_index,
        is_completed = excluded.is_completed
      """;
    command.Parameters.AddWithValue("$kind", progress.RosaryKind.ToString());
    command.Parameters.AddWithValue("$set", progress.MysterySet.ToString());
    command.Parameters.AddWithValue("$index", progress.StepIndex);
    command.Parameters.AddWithValue("$completed", progress.IsCompleted ? 1 : 0);
    await command.ExecuteNonQueryAsync();
  }

  /// <inheritdoc />
  public async Task ClearAsync(RosaryKind kind)
  {
    await using var connection = database.OpenConnection();
    await using var command = connection.CreateCommand();
    command.CommandText = "DELETE FROM rosary_progress WHERE rosary_kind = $kind";
    command.Parameters.AddWithValue("$kind", kind.ToString());
    await command.ExecuteNonQueryAsync();
  }
}