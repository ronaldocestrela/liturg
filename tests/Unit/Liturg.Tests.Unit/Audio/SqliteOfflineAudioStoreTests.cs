using Liturg.Client.Device.Storage;
using Liturg.Client.Shared.Abstractions;

namespace Liturg.Tests.Unit.Audio;

/// <summary>
/// Testes unitários para <see cref="SqliteOfflineAudioStore"/> (tabela <c>offline_audio_tracks</c> e arquivos privados em disco).
/// </summary>
public sealed class SqliteOfflineAudioStoreTests : IDisposable
{
  private readonly string _tempDir;
  private readonly LiturgSqliteDatabase _database;
  private readonly SqliteOfflineAudioStore _store;

  public SqliteOfflineAudioStoreTests()
  {
    _tempDir = Path.Combine(Path.GetTempPath(), $"liturg-offline-audio-{Guid.NewGuid():N}");
    Directory.CreateDirectory(_tempDir);
    _database = new LiturgSqliteDatabase(Path.Combine(_tempDir, "liturg.db"));
    _store = new SqliteOfflineAudioStore(_database, Path.Combine(_tempDir, "audio_cache"));
  }

  [Fact]
  public async Task SaveTrackStreamAsync_grava_arquivo_privado_e_persiste_metadados_no_sqlite()
  {
    var bytes = new byte[] { 0x49, 0x44, 0x33, 0x03, 0x00, 0x11, 0x22, 0x33 };
    var now = new DateTimeOffset(2026, 12, 30, 10, 0, 0, TimeSpan.Zero);
    using var stream = new MemoryStream(bytes);

    var saveResult = await _store.SaveTrackStreamAsync(
      new OfflineAudioTrackWriteRequest(
        ResourceKey: "liturgy:2026-12-30:gospel",
        Scope: "LiturgySection",
        Title: "Evangelho",
        Subtitle: "Oitava do Natal",
        SectionKey: "Gospel",
        DurationSeconds: 95,
        DownloadedAtUtc: now),
      stream);

    Assert.True(saveResult.IsSuccess);
    Assert.Equal(bytes.Length, saveResult.Value.FileSizeBytes);

    var loaded = await _store.TryGetAsync("liturgy:2026-12-30:gospel");
    Assert.NotNull(loaded);
    Assert.Equal("Evangelho", loaded!.Title);
    Assert.Equal(95, loaded.DurationSeconds);

    var filePath = _store.ResolveExistingFilePath(loaded);
    Assert.NotNull(filePath);
    Assert.True(File.Exists(filePath));
    Assert.Equal(bytes, await File.ReadAllBytesAsync(filePath!));

    var summary = await _store.GetSummaryAsync();
    Assert.Equal(1, summary.TrackCount);
    Assert.Equal(bytes.Length, summary.TotalBytes);
  }

  [Fact]
  public async Task ListByResourcePrefixAsync_e_DeleteAsync_e_ClearAllAsync_gerenciam_espaco_corretamente()
  {
    var now = new DateTimeOffset(2026, 12, 30, 10, 0, 0, TimeSpan.Zero);
    await SaveSampleAsync("liturgy:2026-12-30:first", "FirstReading", 128, now);
    await SaveSampleAsync("liturgy:2026-12-30:gospel", "Gospel", 256, now);
    await SaveSampleAsync("bible:chapter:1", "chapter-1", 512, now);

    var liturgyTracks = await _store.ListByResourcePrefixAsync("liturgy:2026-12-30:");
    Assert.Equal(2, liturgyTracks.Count);

    var summaryBefore = await _store.GetSummaryAsync();
    Assert.Equal(3, summaryBefore.TrackCount);
    Assert.Equal(128 + 256 + 512, summaryBefore.TotalBytes);

    var deleteResult = await _store.DeleteAsync("liturgy:2026-12-30:first");
    Assert.True(deleteResult.IsSuccess);
    Assert.Null(await _store.TryGetAsync("liturgy:2026-12-30:first"));

    var clearResult = await _store.ClearAllAsync();
    Assert.True(clearResult.IsSuccess);

    var summaryAfter = await _store.GetSummaryAsync();
    Assert.Equal(0, summaryAfter.TrackCount);
    Assert.Equal(0, summaryAfter.TotalBytes);
    Assert.Empty(Directory.EnumerateFiles(_store.CacheDirectory));
  }

  [Fact]
  public async Task SaveTrackStreamAsync_falha_quando_stream_vazio_sem_deixar_arquivo_temporario()
  {
    using var emptyStream = new MemoryStream();
    var result = await _store.SaveTrackStreamAsync(
      new OfflineAudioTrackWriteRequest(
        "bible:chapter:99",
        "BibleChapter",
        "Êxodo 1",
        "Desafio Bíblico",
        "chapter-99",
        120,
        DateTimeOffset.UtcNow),
      emptyStream);

    Assert.True(result.IsFailure);
    Assert.Equal("audio.offline_empty_stream", result.Error.Code);
    Assert.Empty(Directory.EnumerateFiles(_store.CacheDirectory));
  }

  private async Task SaveSampleAsync(string key, string sectionKey, int size, DateTimeOffset now)
  {
    using var ms = new MemoryStream(new byte[size]);
    var result = await _store.SaveTrackStreamAsync(
      new OfflineAudioTrackWriteRequest(key, "LiturgySection", sectionKey, null, sectionKey, 60, now),
      ms);
    Assert.True(result.IsSuccess);
  }

  public void Dispose()
  {
    try
    {
      if (Directory.Exists(_tempDir))
      {
        Directory.Delete(_tempDir, recursive: true);
      }
    }
    catch
    {
      // Limpeza de melhor esforço do diretório temporário de teste.
    }
  }
}
