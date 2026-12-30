using System.Text.Json;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Liturg.Client.Shared.Services;
using Microsoft.JSInterop;

namespace Liturg.Web.Client.Services;

/// <summary>
/// Cache local inteligente (LRU) de capítulos bíblicos no <c>localStorage</c> do navegador Web/PWA.
/// </summary>
/// <remarks>
/// Mantém limite conservador de 28 capítulos recentes e pré-carrega os próximos 3 dias para respeitar com folga
/// a cota aproximada de 5 MB do navegador sem inflar o carregamento inicial do Blazor WASM (ADR-0054).
/// </remarks>
/// <param name="js">Runtime de interoperabilidade JavaScript com <c>window.liturgStorage</c>.</param>
public sealed class LocalStorageBibleChapterCacheStore(IJSRuntime js) : IBibleChapterCacheStore
{
  private const string ChapterKeyPrefix = "liturg.bible.ch.";
  private const string LruIndexKey = "liturg.bible.ch.lru";
  private const int EmergencyEvictBatch = 5;

  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  /// <inheritdoc />
  public int MaxCachedChapters => 28;

  /// <inheritdoc />
  public int PreloadDaysAhead => 3;

  /// <inheritdoc />
  public async Task<BibleChapterTextJson?> TryGetAsync(int canonicalIndex, CancellationToken ct = default)
  {
    try
    {
      var raw = await js.InvokeAsync<string?>("liturgStorage.getItem", ct, ChapterKey(canonicalIndex));
      if (string.IsNullOrWhiteSpace(raw))
      {
        return null;
      }

      var chapter = JsonSerializer.Deserialize<BibleChapterTextJson>(raw, JsonOptions);
      if (chapter is null)
      {
        return null;
      }

      var order = await ReadLruOrderAsync(ct);
      var (updated, _) = BibleChapterLruIndex.Touch(order, canonicalIndex, MaxCachedChapters);
      await WriteLruOrderAsync(updated, ct);
      return chapter;
    }
    catch
    {
      return null;
    }
  }

  /// <inheritdoc />
  public async Task SaveAsync(BibleChapterTextJson chapter, CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(chapter);
    await SaveManyAsync([chapter], ct);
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

    try
    {
      var order = await ReadLruOrderAsync(ct);
      foreach (var chapter in list)
      {
        var serialized = JsonSerializer.Serialize(chapter, JsonOptions);
        var (updated, evicted) = BibleChapterLruIndex.Touch(order, chapter.CanonicalIndex, MaxCachedChapters);
        foreach (var oldIndex in evicted)
        {
          await RemoveChapterSilentAsync(oldIndex, ct);
        }

        if (!await TrySetItemAsync(ChapterKey(chapter.CanonicalIndex), serialized, ct))
        {
          // Se o navegador sinalizar cota cheia, libera os 5 capítulos mais antigos e tenta uma vez mais.
          var (trimmed, extraEvicted) = BibleChapterLruIndex.EvictOldest(updated, EmergencyEvictBatch);
          foreach (var oldIndex in extraEvicted)
          {
            await RemoveChapterSilentAsync(oldIndex, ct);
          }

          if (!await TrySetItemAsync(ChapterKey(chapter.CanonicalIndex), serialized, ct))
          {
            order = trimmed;
            continue;
          }

          order = trimmed;
          continue;
        }

        order = updated;
      }

      await WriteLruOrderAsync(order, ct);
    }
    catch
    {
      // localStorage indisponível — falha silenciosa sem impactar a leitura.
    }
  }

  /// <inheritdoc />
  public async Task<bool> ContainsAsync(int canonicalIndex, CancellationToken ct = default)
  {
    try
    {
      var raw = await js.InvokeAsync<string?>("liturgStorage.getItem", ct, ChapterKey(canonicalIndex));
      return !string.IsNullOrWhiteSpace(raw);
    }
    catch
    {
      return false;
    }
  }

  private async Task<IReadOnlyList<int>> ReadLruOrderAsync(CancellationToken ct)
  {
    try
    {
      var raw = await js.InvokeAsync<string?>("liturgStorage.getItem", ct, LruIndexKey);
      if (string.IsNullOrWhiteSpace(raw))
      {
        return [];
      }

      return JsonSerializer.Deserialize<int[]>(raw, JsonOptions) ?? [];
    }
    catch
    {
      return [];
    }
  }

  private async Task WriteLruOrderAsync(IReadOnlyList<int> order, CancellationToken ct)
  {
    try
    {
      var serialized = JsonSerializer.Serialize(order, JsonOptions);
      await js.InvokeVoidAsync("liturgStorage.setItem", ct, LruIndexKey, serialized);
    }
    catch
    {
      // Ignora erro de persistência do índice LRU.
    }
  }

  private async Task<bool> TrySetItemAsync(string key, string value, CancellationToken ct)
  {
    try
    {
      await js.InvokeVoidAsync("liturgStorage.setItem", ct, key, value);
      return true;
    }
    catch
    {
      return false;
    }
  }

  private async Task RemoveChapterSilentAsync(int canonicalIndex, CancellationToken ct)
  {
    try
    {
      await js.InvokeVoidAsync("liturgStorage.removeItem", ct, ChapterKey(canonicalIndex));
    }
    catch
    {
      // Ignora erro na remoção.
    }
  }

  private static string ChapterKey(int canonicalIndex) => $"{ChapterKeyPrefix}{canonicalIndex}";
}
