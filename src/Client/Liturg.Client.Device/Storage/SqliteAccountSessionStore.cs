using System.Text.Json;
using Liturg.Client.Shared.Abstractions;
using Microsoft.Data.Sqlite;

namespace Liturg.Client.Device.Storage;

/// <summary>
/// Sessão de conta no SQLite.
/// </summary>
public sealed class SqliteAccountSessionStore(LiturgSqliteDatabase database) : IAccountSessionStore
{
  /// <inheritdoc />
  public string? Email { get; private set; }

  /// <inheritdoc />
  public string? DisplayName { get; private set; }

  /// <inheritdoc />
  public string? AccessToken { get; private set; }

  /// <inheritdoc />
  public string? RefreshToken { get; private set; }

  /// <inheritdoc />
  public bool IsAuthenticated => !string.IsNullOrEmpty(AccessToken);

  /// <inheritdoc />
  public async Task LoadAsync()
  {
    await using var connection = database.OpenConnection();
    await using var command = connection.CreateCommand();
    command.CommandText = "SELECT json FROM account_session WHERE id = 1";
    var scalar = await command.ExecuteScalarAsync();
    if (scalar is not string json || string.IsNullOrWhiteSpace(json))
    {
      return;
    }

    var dto = JsonSerializer.Deserialize<StoredSession>(json);
    if (dto is null)
    {
      return;
    }

    AccessToken = dto.AccessToken;
    RefreshToken = dto.RefreshToken;
    Email = dto.Email;
    DisplayName = dto.DisplayName;
  }

  /// <inheritdoc />
  public async Task SaveSessionAsync(
    string accessToken,
    string refreshToken,
    string email,
    string displayName)
  {
    AccessToken = accessToken;
    RefreshToken = refreshToken;
    Email = email;
    DisplayName = displayName;
    await PersistAsync(new StoredSession(accessToken, refreshToken, email, displayName));
  }

  /// <inheritdoc />
  public async Task ClearAsync()
  {
    AccessToken = null;
    RefreshToken = null;
    Email = null;
    DisplayName = null;
    await using var connection = database.OpenConnection();
    await using var command = connection.CreateCommand();
    command.CommandText = "DELETE FROM account_session WHERE id = 1";
    await command.ExecuteNonQueryAsync();
  }

  /// <inheritdoc />
  public async Task UpdateAccessAsync(string accessToken, string refreshToken)
  {
    AccessToken = accessToken;
    RefreshToken = refreshToken;
    if (Email is null || DisplayName is null)
    {
      return;
    }

    await PersistAsync(new StoredSession(accessToken, refreshToken, Email, DisplayName));
  }

  private async Task PersistAsync(StoredSession dto)
  {
    await using var connection = database.OpenConnection();
    await using var command = connection.CreateCommand();
    command.CommandText = """
      INSERT INTO account_session (id, json) VALUES (1, $json)
      ON CONFLICT(id) DO UPDATE SET json = excluded.json
      """;
    command.Parameters.AddWithValue("$json", JsonSerializer.Serialize(dto));
    await command.ExecuteNonQueryAsync();
  }

  private sealed record StoredSession(
    string AccessToken,
    string RefreshToken,
    string Email,
    string DisplayName);
}