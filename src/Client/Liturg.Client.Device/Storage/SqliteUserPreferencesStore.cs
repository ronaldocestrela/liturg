using Liturg.Client.Shared.Abstractions;
using Liturg.SharedKernel;
using Liturg.UI.Razor.Theme;
using Microsoft.Data.Sqlite;

namespace Liturg.Client.Device.Storage;

/// <summary>
/// Preferências persistidas em SQLite.
/// </summary>
public sealed class SqliteUserPreferencesStore(LiturgSqliteDatabase database) : IUserPreferencesStore
{
  /// <inheritdoc />
  public decimal ReadingScale { get; private set; } = 1.0m;

  /// <inheritdoc />
  public LiturgAppearance Appearance { get; private set; } = LiturgAppearance.Pergaminho;

  /// <inheritdoc />
  public bool HapticsEnabled { get; private set; } = true;

  /// <inheritdoc />
  public async Task LoadAsync()
  {
    await using var connection = database.OpenConnection();
    await using var command = connection.CreateCommand();
    command.CommandText = """
      SELECT reading_scale, appearance, haptics_enabled
      FROM user_preferences WHERE id = 1
      """;
    await using var reader = await command.ExecuteReaderAsync();
    if (!await reader.ReadAsync())
    {
      return;
    }

    var scale = reader.GetDecimal(0);
    if (SharedKernel.ReadingScale.Create(scale).IsSuccess)
    {
      ReadingScale = scale;
    }

    Appearance = ParseAppearance(reader.GetString(1));
    HapticsEnabled = reader.GetInt64(2) != 0;
  }

  /// <inheritdoc />
  public async Task SaveAsync(decimal scale, LiturgAppearance appearance, bool hapticsEnabled)
  {
    if (!SharedKernel.ReadingScale.Create(scale).IsSuccess)
    {
      return;
    }

    ReadingScale = scale;
    Appearance = appearance;
    HapticsEnabled = hapticsEnabled;

    await using var connection = database.OpenConnection();
    await using var command = connection.CreateCommand();
    command.CommandText = """
      INSERT INTO user_preferences (id, reading_scale, appearance, haptics_enabled)
      VALUES (1, $scale, $appearance, $haptics)
      ON CONFLICT(id) DO UPDATE SET
        reading_scale = excluded.reading_scale,
        appearance = excluded.appearance,
        haptics_enabled = excluded.haptics_enabled
      """;
    command.Parameters.AddWithValue("$scale", scale);
    command.Parameters.AddWithValue("$appearance", AppearanceToken(appearance));
    command.Parameters.AddWithValue("$haptics", hapticsEnabled ? 1 : 0);
    await command.ExecuteNonQueryAsync();
  }

  private static LiturgAppearance ParseAppearance(string? token) => token?.ToLowerInvariant() switch
  {
    "sistema" => LiturgAppearance.Sistema,
    "vigilia" => LiturgAppearance.Vigilia,
    _ => LiturgAppearance.Pergaminho
  };

  private static string AppearanceToken(LiturgAppearance appearance) => appearance switch
  {
    LiturgAppearance.Sistema => "sistema",
    LiturgAppearance.Vigilia => "vigilia",
    _ => "pergaminho"
  };
}