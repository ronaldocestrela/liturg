using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Liturg.Client.Shared.Abstractions;
using Liturg.SharedKernel;
using Microsoft.Data.Sqlite;

namespace Liturg.Client.Device.Storage;

/// <summary>
/// Armazenamento offline privado de faixas de áudio MP3 no cliente Mobile (.NET MAUI),
/// combinando índice na tabela SQLite <c>offline_audio_tracks</c> com arquivos salvos em
/// <c>FileSystem.AppDataDirectory/audio_cache/{hash}.mp3</c> (ADR-0057).
/// </summary>
public sealed class SqliteOfflineAudioStore : IOfflineAudioStore
{
  private readonly LiturgSqliteDatabase _database;
  private readonly string _cacheDirectory;

  /// <summary>
  /// Inicializa o armazenamento offline de áudios com o banco SQLite e o diretório privado informados.
  /// </summary>
  /// <param name="database">Banco SQLite local do aplicativo.</param>
  /// <param name="cacheDirectory">Diretório privado dedicado aos arquivos MP3 baixados (ex.: <c>AppDataDirectory/audio_cache</c>).</param>
  public SqliteOfflineAudioStore(LiturgSqliteDatabase database, string cacheDirectory)
  {
    _database = database ?? throw new ArgumentNullException(nameof(database));
    if (string.IsNullOrWhiteSpace(cacheDirectory))
    {
      throw new ArgumentException("O diretório de cache offline de áudio não pode ser vazio.", nameof(cacheDirectory));
    }

    _cacheDirectory = Path.GetFullPath(cacheDirectory);
  }

  /// <inheritdoc />
  public bool IsSupported => true;

  /// <summary>
  /// Caminho absoluto do diretório privado onde os arquivos MP3 são armazenados.
  /// </summary>
  public string CacheDirectory => _cacheDirectory;

  /// <inheritdoc />
  public async Task<OfflineAudioTrackRecord?> TryGetAsync(string resourceKey, CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(resourceKey))
    {
      return null;
    }

    await using var connection = _database.OpenConnection();
    await using var command = connection.CreateCommand();
    command.CommandText = """
      SELECT resource_key, scope, title, subtitle, section_key, local_file_name,
             file_size_bytes, duration_seconds, downloaded_at_utc, last_played_at_utc
      FROM offline_audio_tracks
      WHERE resource_key = $key
      LIMIT 1
      """;
    command.Parameters.AddWithValue("$key", resourceKey);

    await using var reader = await command.ExecuteReaderAsync(ct);
    if (!await reader.ReadAsync(ct))
    {
      return null;
    }

    return ReadRecord(reader);
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<OfflineAudioTrackRecord>> ListAllAsync(CancellationToken ct = default)
  {
    await using var connection = _database.OpenConnection();
    await using var command = connection.CreateCommand();
    command.CommandText = """
      SELECT resource_key, scope, title, subtitle, section_key, local_file_name,
             file_size_bytes, duration_seconds, downloaded_at_utc, last_played_at_utc
      FROM offline_audio_tracks
      ORDER BY downloaded_at_utc DESC, resource_key ASC
      """;

    var list = new List<OfflineAudioTrackRecord>();
    await using var reader = await command.ExecuteReaderAsync(ct);
    while (await reader.ReadAsync(ct))
    {
      list.Add(ReadRecord(reader));
    }

    return list;
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<OfflineAudioTrackRecord>> ListByResourcePrefixAsync(
    string resourceKeyPrefix,
    CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(resourceKeyPrefix))
    {
      return [];
    }

    await using var connection = _database.OpenConnection();
    await using var command = connection.CreateCommand();
    command.CommandText = """
      SELECT resource_key, scope, title, subtitle, section_key, local_file_name,
             file_size_bytes, duration_seconds, downloaded_at_utc, last_played_at_utc
      FROM offline_audio_tracks
      WHERE resource_key LIKE $prefix ESCAPE '\'
      ORDER BY resource_key ASC
      """;
    var escaped = resourceKeyPrefix
      .Replace("\\", "\\\\", StringComparison.Ordinal)
      .Replace("%", "\\%", StringComparison.Ordinal)
      .Replace("_", "\\_", StringComparison.Ordinal);
    command.Parameters.AddWithValue("$prefix", escaped + "%");

    var list = new List<OfflineAudioTrackRecord>();
    await using var reader = await command.ExecuteReaderAsync(ct);
    while (await reader.ReadAsync(ct))
    {
      list.Add(ReadRecord(reader));
    }

    return list;
  }

  /// <inheritdoc />
  public async Task<Result<OfflineAudioTrackRecord>> SaveTrackStreamAsync(
    OfflineAudioTrackWriteRequest request,
    Stream audioStream,
    CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(request);
    ArgumentNullException.ThrowIfNull(audioStream);

    if (string.IsNullOrWhiteSpace(request.ResourceKey))
    {
      return Result.Failure<OfflineAudioTrackRecord>(new Error(
        "audio.offline_invalid_key",
        "Chave de recurso inválida para gravação offline.",
        ErrorType.Validation));
    }

    var localFileName = BuildOpaqueFileName(request.ResourceKey);
    var finalPath = Path.Combine(_cacheDirectory, localFileName);
    var tempPath = $"{finalPath}.{Guid.NewGuid():N}.tmp";

    try
    {
      Directory.CreateDirectory(_cacheDirectory);

      long totalBytes;
      await using (var fileStream = new FileStream(
        tempPath,
        FileMode.Create,
        FileAccess.Write,
        FileShare.None,
        bufferSize: 64 * 1024,
        useAsync: true))
      {
        await audioStream.CopyToAsync(fileStream, ct);
        await fileStream.FlushAsync(ct);
        totalBytes = fileStream.Length;
      }

      if (totalBytes <= 0)
      {
        TryDeleteFile(tempPath);
        return Result.Failure<OfflineAudioTrackRecord>(new Error(
          "audio.offline_empty_stream",
          "O arquivo de áudio baixado está vazio.",
          ErrorType.ExternalFailure));
      }

      File.Move(tempPath, finalPath, overwrite: true);

      var timestamp = request.DownloadedAtUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
      await using var connection = _database.OpenConnection();
      await using var upsert = connection.CreateCommand();
      upsert.CommandText = """
        INSERT INTO offline_audio_tracks (
          resource_key, scope, title, subtitle, section_key, local_file_name,
          file_size_bytes, duration_seconds, downloaded_at_utc, last_played_at_utc
        )
        VALUES (
          $key, $scope, $title, $subtitle, $section, $fileName,
          $size, $duration, $downloadedAt, $lastPlayedAt
        )
        ON CONFLICT(resource_key) DO UPDATE SET
          scope = excluded.scope,
          title = excluded.title,
          subtitle = excluded.subtitle,
          section_key = excluded.section_key,
          local_file_name = excluded.local_file_name,
          file_size_bytes = excluded.file_size_bytes,
          duration_seconds = excluded.duration_seconds,
          downloaded_at_utc = excluded.downloaded_at_utc,
          last_played_at_utc = excluded.last_played_at_utc
        """;
      upsert.Parameters.AddWithValue("$key", request.ResourceKey);
      upsert.Parameters.AddWithValue("$scope", request.Scope);
      upsert.Parameters.AddWithValue("$title", request.Title);
      upsert.Parameters.AddWithValue("$subtitle", (object?)request.Subtitle ?? DBNull.Value);
      upsert.Parameters.AddWithValue("$section", request.SectionKey);
      upsert.Parameters.AddWithValue("$fileName", localFileName);
      upsert.Parameters.AddWithValue("$size", totalBytes);
      upsert.Parameters.AddWithValue("$duration", (object?)request.DurationSeconds ?? DBNull.Value);
      upsert.Parameters.AddWithValue("$downloadedAt", timestamp);
      upsert.Parameters.AddWithValue("$lastPlayedAt", timestamp);
      await upsert.ExecuteNonQueryAsync(ct);

      return Result.Success(new OfflineAudioTrackRecord(
        ResourceKey: request.ResourceKey,
        Scope: request.Scope,
        Title: request.Title,
        Subtitle: request.Subtitle,
        SectionKey: request.SectionKey,
        LocalFileName: localFileName,
        FileSizeBytes: totalBytes,
        DurationSeconds: request.DurationSeconds,
        DownloadedAtUtc: request.DownloadedAtUtc.ToUniversalTime(),
        LastPlayedAtUtc: request.DownloadedAtUtc.ToUniversalTime()));
    }
    catch (OperationCanceledException)
    {
      TryDeleteFile(tempPath);
      return Result.Failure<OfflineAudioTrackRecord>(new Error(
        "audio.offline_cancelled",
        "Download cancelado.",
        ErrorType.Validation));
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SqliteException)
    {
      TryDeleteFile(tempPath);
      return Result.Failure<OfflineAudioTrackRecord>(new Error(
        "audio.offline_storage_error",
        "Não foi possível salvar o áudio offline neste dispositivo.",
        ErrorType.ExternalFailure));
    }
  }

  /// <inheritdoc />
  public async Task TouchLastPlayedAsync(string resourceKey, DateTimeOffset playedAtUtc, CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(resourceKey))
    {
      return;
    }

    await using var connection = _database.OpenConnection();
    await using var command = connection.CreateCommand();
    command.CommandText = """
      UPDATE offline_audio_tracks
      SET last_played_at_utc = $now
      WHERE resource_key = $key
      """;
    command.Parameters.AddWithValue("$now", playedAtUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
    command.Parameters.AddWithValue("$key", resourceKey);
    await command.ExecuteNonQueryAsync(ct);
  }

  /// <inheritdoc />
  public async Task<Result> DeleteAsync(string resourceKey, CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(resourceKey))
    {
      return Result.Success();
    }

    try
    {
      var existing = await TryGetAsync(resourceKey, ct);
      await using var connection = _database.OpenConnection();
      await using var command = connection.CreateCommand();
      command.CommandText = """
        DELETE FROM offline_audio_tracks
        WHERE resource_key = $key
        """;
      command.Parameters.AddWithValue("$key", resourceKey);
      await command.ExecuteNonQueryAsync(ct);

      if (existing is not null)
      {
        var filePath = ResolveSafePath(existing.LocalFileName);
        if (filePath is not null)
        {
          TryDeleteFile(filePath);
        }
      }

      return Result.Success();
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SqliteException)
    {
      return Result.Failure(new Error(
        "audio.offline_delete_error",
        "Não foi possível remover o áudio offline.",
        ErrorType.ExternalFailure));
    }
  }

  /// <inheritdoc />
  public async Task<Result> ClearAllAsync(CancellationToken ct = default)
  {
    try
    {
      await using var connection = _database.OpenConnection();
      await using var command = connection.CreateCommand();
      command.CommandText = "DELETE FROM offline_audio_tracks";
      await command.ExecuteNonQueryAsync(ct);

      if (Directory.Exists(_cacheDirectory))
      {
        foreach (var file in Directory.EnumerateFiles(_cacheDirectory))
        {
          TryDeleteFile(file);
        }
      }

      return Result.Success();
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SqliteException)
    {
      return Result.Failure(new Error(
        "audio.offline_clear_error",
        "Não foi possível limpar os downloads offline.",
        ErrorType.ExternalFailure));
    }
  }

  /// <inheritdoc />
  public async Task<OfflineAudioStorageSummary> GetSummaryAsync(CancellationToken ct = default)
  {
    await using var connection = _database.OpenConnection();
    await using var command = connection.CreateCommand();
    command.CommandText = """
      SELECT COUNT(*), COALESCE(SUM(file_size_bytes), 0)
      FROM offline_audio_tracks
      """;

    await using var reader = await command.ExecuteReaderAsync(ct);
    if (!await reader.ReadAsync(ct))
    {
      return OfflineAudioStorageSummary.Empty;
    }

    var count = reader.IsDBNull(0) ? 0 : reader.GetInt32(0);
    var totalBytes = reader.IsDBNull(1) ? 0L : reader.GetInt64(1);
    return new OfflineAudioStorageSummary(count, totalBytes);
  }

  /// <inheritdoc />
  public string? ResolveExistingFilePath(OfflineAudioTrackRecord track)
  {
    ArgumentNullException.ThrowIfNull(track);
    var path = ResolveSafePath(track.LocalFileName);
    return path is not null && File.Exists(path) ? path : null;
  }

  /// <summary>
  /// Gera um nome de arquivo opaco e seguro baseado em SHA-256 da chave canônica.
  /// </summary>
  /// <param name="resourceKey">Chave canônica da faixa.</param>
  public static string BuildOpaqueFileName(string resourceKey)
  {
    var hash = SHA256.HashData(Encoding.UTF8.GetBytes(resourceKey.Trim().ToLowerInvariant()));
    return $"{Convert.ToHexString(hash).ToLowerInvariant()}.mp3";
  }

  private string? ResolveSafePath(string localFileName)
  {
    if (string.IsNullOrWhiteSpace(localFileName))
    {
      return null;
    }

    var sanitized = Path.GetFileName(localFileName);
    var fullPath = Path.GetFullPath(Path.Combine(_cacheDirectory, sanitized));
    return fullPath.StartsWith(_cacheDirectory, StringComparison.Ordinal)
      ? fullPath
      : null;
  }

  private static OfflineAudioTrackRecord ReadRecord(SqliteDataReader reader)
  {
    var downloadedAt = DateTimeOffset.Parse(reader.GetString(8), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
    var lastPlayedAt = DateTimeOffset.Parse(reader.GetString(9), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    return new OfflineAudioTrackRecord(
      ResourceKey: reader.GetString(0),
      Scope: reader.GetString(1),
      Title: reader.GetString(2),
      Subtitle: reader.IsDBNull(3) ? null : reader.GetString(3),
      SectionKey: reader.GetString(4),
      LocalFileName: reader.GetString(5),
      FileSizeBytes: reader.GetInt64(6),
      DurationSeconds: reader.IsDBNull(7) ? null : reader.GetInt32(7),
      DownloadedAtUtc: downloadedAt,
      LastPlayedAtUtc: lastPlayedAt);
  }

  private static void TryDeleteFile(string path)
  {
    try
    {
      if (File.Exists(path))
      {
        File.Delete(path);
      }
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
    {
      // Melhor esforço na limpeza de arquivos temporários ou órfãos.
    }
  }
}
