using Microsoft.Data.Sqlite;

namespace Liturg.Client.Device.Storage;

/// <summary>
/// Abre o banco SQLite do aplicativo e garante o esquema.
/// </summary>
public sealed class LiturgSqliteDatabase
{
  private readonly string _path;
  private bool _initialized;

  /// <summary>
  /// Cria o accessor com caminho do arquivo.
  /// </summary>
  public LiturgSqliteDatabase(string databasePath)
  {
    _path = databasePath;
  }

  /// <summary>
  /// Abre conexão com o esquema aplicado.
  /// </summary>
  public SqliteConnection OpenConnection()
  {
    var connection = new SqliteConnection($"Data Source={_path}");
    connection.Open();
    EnsureSchema(connection);
    return connection;
  }

  private void EnsureSchema(SqliteConnection connection)
  {
    if (_initialized)
    {
      return;
    }

    using var command = connection.CreateCommand();
    command.CommandText = """
      CREATE TABLE IF NOT EXISTS user_preferences (
        id INTEGER PRIMARY KEY CHECK (id = 1),
        reading_scale REAL NOT NULL,
        appearance TEXT NOT NULL,
        haptics_enabled INTEGER NOT NULL
      );

      CREATE TABLE IF NOT EXISTS rosary_progress (
        rosary_kind TEXT PRIMARY KEY,
        mystery_set TEXT NOT NULL,
        step_index INTEGER NOT NULL,
        is_completed INTEGER NOT NULL
      );

      CREATE TABLE IF NOT EXISTS liturgy_day_cache (
        date_key TEXT PRIMARY KEY,
        origin TEXT NOT NULL,
        json TEXT NOT NULL
      );

      CREATE TABLE IF NOT EXISTS favorite_state (
        id INTEGER PRIMARY KEY CHECK (id = 1),
        version INTEGER NOT NULL,
        prayer_ids_json TEXT NOT NULL
      );

      CREATE TABLE IF NOT EXISTS account_session (
        id INTEGER PRIMARY KEY CHECK (id = 1),
        json TEXT NOT NULL
      );

      CREATE TABLE IF NOT EXISTS rosary_completion_state (
        id INTEGER PRIMARY KEY CHECK (id = 1),
        version INTEGER NOT NULL,
        entries_json TEXT NOT NULL
      );

      CREATE TABLE IF NOT EXISTS favorite_milestone (
        id INTEGER PRIMARY KEY CHECK (id = 1),
        reached_date TEXT NULL
      );

      CREATE TABLE IF NOT EXISTS celebrated_achievements (
        achievement_id TEXT PRIMARY KEY
      );

      CREATE TABLE IF NOT EXISTS devotional_activity_state (
        id INTEGER PRIMARY KEY CHECK (id = 1),
        version INTEGER NOT NULL,
        entries_json TEXT NOT NULL
      );

      CREATE TABLE IF NOT EXISTS bible_chapter_cache (
        canonical_index INTEGER PRIMARY KEY,
        content_hash TEXT NOT NULL,
        json TEXT NOT NULL,
        last_accessed_utc TEXT NOT NULL
      );

      CREATE TABLE IF NOT EXISTS offline_audio_tracks (
        resource_key TEXT PRIMARY KEY,
        scope TEXT NOT NULL,
        title TEXT NOT NULL,
        subtitle TEXT NULL,
        section_key TEXT NOT NULL,
        local_file_name TEXT NOT NULL,
        file_size_bytes INTEGER NOT NULL,
        duration_seconds INTEGER NULL,
        downloaded_at_utc TEXT NOT NULL,
        last_played_at_utc TEXT NOT NULL
      );
      """;
    command.ExecuteNonQuery();
    _initialized = true;
  }
}