using System.Globalization;
using System.Text.Json;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Microsoft.Data.Sqlite;

namespace Liturg.Client.Device.Storage;

/// <summary>
/// Cache local inteligente (LRU) de capítulos bíblicos em SQLite para o cliente Mobile (.NET MAUI).
/// </summary>
/// <remarks>
/// Mantém até 150 capítulos recentes na tabela <c>bible_chapter_cache</c> e pré-carrega os próximos 7 dias (ADR-0054).
/// </remarks>
/// <param name="database">Banco SQLite local do dispositivo.</param>
/// <param name="maxCachedChapters">Capacidade máxima opcional de capítulos (padrão: 150).</param>
public sealed class SqliteBibleChapterCacheStore(
  LiturgSqliteDatabase database,
  int maxCachedChapters = 150) : IBibleChapterCacheStore
{
  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  /// <inheritdoc />
  public int MaxCachedChapters { get; } = Math.Max(1, maxCachedChapters);

  /// <inheritdoc />
  public int PreloadDaysAhead => 7;

  /// <inheritdoc />
  public async Task<BibleChapterTextJson?> TryGetAsync(int canonicalIndex, CancellationToken ct = default)
  {
    await using var connection = database.OpenConnection();
    await using var selectCmd = connection.CreateCommand();
    selectCmd.CommandText = """
      SELECT json FROM bible_chapter_cache
      WHERE canonical_index = $idx
      """;
    selectCmd.Parameters.AddWithValue("$idx", canonicalIndex);

    var scalar = await selectCmd.ExecuteScalarAsync(ct);
    if (scalar is not string json || string.IsNullOrWhiteSpace(json))
    {
      return null;
    }

    var chapter = JsonSerializer.Deserialize<BibleChapterTextJson>(json, JsonOptions);
    if (chapter is null)
    {
      return null;
    }

    await using var touchCmd = connection.CreateCommand();
    touchCmd.CommandText = """
      UPDATE bible_chapter_cache
      SET last_accessed_utc = $now
      WHERE canonical_index = $idx
      """;
    touchCmd.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
    touchCmd.Parameters.AddWithValue("$idx", canonicalIndex);
    await touchCmd.ExecuteNonQueryAsync(ct);

    return chapter;
  }

  /// <inheritdoc />
  public Task SaveAsync(BibleChapterTextJson chapter, CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(chapter);
    return SaveManyAsync([chapter], ct);
  }

  /// <inheritdoc />
  public async Task SaveManyAsync(IEnumerable<BibleChapterTextJson> chapters, CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(chapters);
    var list = chapters.ToList();
    if (list.Count == 0)
    {
      return;
    }

    await using var connection = database.OpenConnection();
    await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(ct);

    var baseUtc = DateTimeOffset.UtcNow;
    for (var i = 0; i < list.Count; i++)
    {
      var chapter = list[i];
      var serialized = JsonSerializer.Serialize(chapter, JsonOptions);
      var timestamp = baseUtc.AddTicks(i).ToString("O", CultureInfo.InvariantCulture);

      await using var upsert = connection.CreateCommand();
      upsert.Transaction = transaction;
      upsert.CommandText = """
        INSERT INTO bible_chapter_cache (canonical_index, content_hash, json, last_accessed_utc)
        VALUES ($idx, $hash, $json, $now)
        ON CONFLICT(canonical_index) DO UPDATE SET
          content_hash = excluded.content_hash,
          json = excluded.json,
          last_accessed_utc = excluded.last_accessed_utc
        """;
      upsert.Parameters.AddWithValue("$idx", chapter.CanonicalIndex);
      upsert.Parameters.AddWithValue("$hash", chapter.ContentHash ?? string.Empty);
      upsert.Parameters.AddWithValue("$json", serialized);
      upsert.Parameters.AddWithValue("$now", timestamp);
      await upsert.ExecuteNonQueryAsync(ct);
    }

    await using var evict = connection.CreateCommand();
    evict.Transaction = transaction;
    evict.CommandText = """
      DELETE FROM bible_chapter_cache
      WHERE canonical_index NOT IN (
        SELECT canonical_index FROM bible_chapter_cache
        ORDER BY last_accessed_utc DESC, canonical_index DESC
        LIMIT $limit
      )
      """;
    evict.Parameters.AddWithValue("$limit", MaxCachedChapters);
    await evict.ExecuteNonQueryAsync(ct);

    await transaction.CommitAsync(ct);
  }

  /// <inheritdoc />
  public async Task<bool> ContainsAsync(int canonicalIndex, CancellationToken ct = default)
  {
    await using var connection = database.OpenConnection();
    await using var command = connection.CreateCommand();
    command.CommandText = """
      SELECT 1 FROM bible_chapter_cache
      WHERE canonical_index = $idx
      LIMIT 1
      """;
    command.Parameters.AddWithValue("$idx", canonicalIndex);
    var result = await command.ExecuteScalarAsync(ct);
    return result is not null;
  }
}
