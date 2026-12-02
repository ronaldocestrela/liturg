using System.Text.Json;
using Liturg.Client.Shared.Abstractions;
using Microsoft.JSInterop;

namespace Liturg.Web.Client.Services;

/// <summary>
/// Favoritos no localStorage.
/// </summary>
public sealed class WebFavoritesStore(IJSRuntime js) : IFavoritesStore
{
  private const string StorageKey = "liturg.favorites";

  private List<string> _ids = [];
  private long _version;

  /// <inheritdoc />
  public long Version => _version;

  /// <inheritdoc />
  public IReadOnlyList<string> PrayerIds => _ids;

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

      var dto = JsonSerializer.Deserialize<StoredFavorites>(json);
      if (dto is null)
      {
        return;
      }

      _ids = dto.PrayerIds ?? [];
      _version = dto.Version;
    }
    catch
    {
      _ids = [];
      _version = 0;
    }
  }

  /// <inheritdoc />
  public bool IsFavorite(string prayerId) => _ids.Contains(prayerId, StringComparer.Ordinal);

  /// <inheritdoc />
  public async Task ToggleAsync(string prayerId)
  {
    await LoadAsync();
    if (_ids.Contains(prayerId, StringComparer.Ordinal))
    {
      _ids.Remove(prayerId);
    }
    else
    {
      _ids.Add(prayerId);
    }

    await PersistAsync();
  }

  /// <inheritdoc />
  public async Task ApplyRemoteAsync(long version, IReadOnlyList<string> prayerIds)
  {
    _version = version;
    _ids = prayerIds.ToList();
    await PersistAsync();
  }

  /// <inheritdoc />
  public async Task SetVersionAsync(long version)
  {
    _version = version;
    await PersistAsync();
  }

  private async Task PersistAsync()
  {
    var json = JsonSerializer.Serialize(new StoredFavorites(_version, _ids));
    await js.InvokeVoidAsync("liturgStorage.setItem", StorageKey, json);
  }

  private sealed record StoredFavorites(long Version, List<string> PrayerIds);
}