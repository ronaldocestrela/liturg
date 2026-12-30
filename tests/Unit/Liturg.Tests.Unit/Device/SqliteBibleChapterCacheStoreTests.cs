using Liturg.Client.Device.Storage;
using Liturg.Client.Shared.ApiContracts;
using Xunit;

namespace Liturg.Tests.Unit.Device;

/// <summary>
/// Testes unitários de persistência e evicção LRU do cache SQLite de capítulos bíblicos (<see cref="SqliteBibleChapterCacheStore"/>).
/// </summary>
public sealed class SqliteBibleChapterCacheStoreTests : IDisposable
{
  private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"liturg-bible-cache-{Guid.NewGuid():N}.db");

  /// <summary>
  /// Salva capítulos em SQLite, recupera com integridade e aplica evicção LRU quando ultrapassa o limite.
  /// </summary>
  [Fact]
  public async Task SaveMany_e_TryGet_persistem_e_aplicam_eviccao_lru()
  {
    var db = new LiturgSqliteDatabase(_dbPath);
    var store = new SqliteBibleChapterCacheStore(db, maxCachedChapters: 2);

    await store.SaveManyAsync([CreateChapter(1), CreateChapter(2)]);
    Assert.True(await store.ContainsAsync(1));
    Assert.True(await store.ContainsAsync(2));

    // Reacessa o capítulo 1 para torná-lo mais recente que o capítulo 2.
    await Task.Delay(10);
    var loaded1 = await store.TryGetAsync(1);
    Assert.NotNull(loaded1);
    Assert.Equal("Gênesis", loaded1!.BookName);

    // Salvar capítulo 3 deve evictar o capítulo 2 (menos recente).
    await Task.Delay(10);
    await store.SaveAsync(CreateChapter(3));

    Assert.True(await store.ContainsAsync(1));
    Assert.False(await store.ContainsAsync(2));
    Assert.True(await store.ContainsAsync(3));
  }

  /// <inheritdoc />
  public void Dispose()
  {
    try
    {
      if (File.Exists(_dbPath))
      {
        File.Delete(_dbPath);
      }
    }
    catch
    {
      // Ignora erro de limpeza do arquivo temporário.
    }
  }

  private static BibleChapterTextJson CreateChapter(int index) =>
    new(
      CanonicalIndex: index,
      BookOrder: 1,
      BookAbbreviation: "Gn",
      BookName: "Gênesis",
      ChapterNumber: index,
      VerseCount: 1,
      CorpusVersion: "v1",
      TranslationName: "Bíblia Sagrada Católica",
      ContentHash: $"hash-{index}",
      Verses: [new BibleVerseJson(1, $"Versículo de teste do capítulo {index}.")]);
}
