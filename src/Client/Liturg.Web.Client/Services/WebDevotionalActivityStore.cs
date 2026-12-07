using System.Text.Json;
using Liturg.Client.Shared.Abstractions;
using Microsoft.JSInterop;

namespace Liturg.Web.Client.Services;

/// <summary>
/// Persistência local em <c>localStorage</c> do histórico append-only de atividades devocionais.
/// </summary>
public sealed class WebDevotionalActivityStore(IJSRuntime js) : IDevotionalActivityStore
{
  private const string StorageKey = "liturg.devotional.activities";

  private List<LocalDevotionalActivity> _entries = [];
  private long _version;

  /// <inheritdoc />
  public long Version => _version;

  /// <inheritdoc />
  public IReadOnlyList<LocalDevotionalActivity> Entries => _entries;

  /// <inheritdoc />
  public async Task LoadAsync()
  {
    try
    {
      var json = await js.InvokeAsync<string?>("liturgStorage.getItem", StorageKey);
      if (string.IsNullOrWhiteSpace(json))
      {
        return;
      }

      var dto = JsonSerializer.Deserialize<StoredActivities>(json);
      if (dto is null)
      {
        return;
      }

      _version = dto.Version;
      _entries = Normalize(dto.Entries ?? []);
    }
    catch
    {
      _version = 0;
      _entries = [];
    }
  }

  /// <inheritdoc />
  public async Task AddAsync(LocalDevotionalActivity entry)
  {
    await LoadAsync();
    if (_entries.Any(e => e.Id == entry.Id))
    {
      return;
    }

    _entries.Add(entry);
    _entries = Normalize(_entries);
    await PersistAsync();
  }

  /// <inheritdoc />
  public async Task MergeRemoteAsync(long version, IReadOnlyList<LocalDevotionalActivity> remoteEntries)
  {
    await LoadAsync();
    var merged = new Dictionary<Guid, LocalDevotionalActivity>();
    foreach (var entry in _entries)
    {
      merged[entry.Id] = entry;
    }

    foreach (var entry in remoteEntries)
    {
      merged[entry.Id] = entry;
    }

    _version = Math.Max(_version, version);
    _entries = Normalize(merged.Values);
    await PersistAsync();
  }

  private async Task PersistAsync()
  {
    var json = JsonSerializer.Serialize(new StoredActivities(_version, _entries));
    await js.InvokeVoidAsync("liturgStorage.setItem", StorageKey, json);
  }

  private static List<LocalDevotionalActivity> Normalize(IEnumerable<LocalDevotionalActivity> items) =>
    items
      .GroupBy(e => e.Id)
      .Select(g => g.First())
      .OrderBy(e => e.CompletedAtUtc)
      .ToList();

  private sealed record StoredActivities(long Version, List<LocalDevotionalActivity> Entries);
}
