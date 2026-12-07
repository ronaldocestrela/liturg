using System.Text.Json;
using Liturg.Client.Shared.Abstractions;
using Microsoft.JSInterop;

namespace Liturg.Web.Client.Services;

/// <summary>
/// Armazena no localStorage os identificadores de conquistas já celebradas no cliente Web/PWA.
/// </summary>
public sealed class WebAchievementCelebrationStore(IJSRuntime js) : IAchievementCelebrationStore
{
  private const string StorageKey = "liturg.celebratedAchievements";

  private HashSet<string> _ids = new(StringComparer.OrdinalIgnoreCase);

  /// <inheritdoc />
  public IReadOnlySet<string> CelebratedIds => _ids;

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

      var items = JsonSerializer.Deserialize<List<string>>(json);
      if (items is null)
      {
        return;
      }

      _ids = items
        .Where(id => !string.IsNullOrWhiteSpace(id))
        .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
    catch
    {
      // Em SSR ou ambientes sem localStorage disponível, mantém o conjunto em memória.
    }
  }

  /// <inheritdoc />
  public async Task MarkCelebratedAsync(IEnumerable<string> achievementIds)
  {
    await LoadAsync();

    var changed = false;
    foreach (var id in achievementIds)
    {
      if (!string.IsNullOrWhiteSpace(id) && _ids.Add(id.Trim()))
      {
        changed = true;
      }
    }

    if (!changed)
    {
      return;
    }

    try
    {
      var json = JsonSerializer.Serialize(_ids.OrderBy(id => id, StringComparer.OrdinalIgnoreCase).ToList());
      await js.InvokeVoidAsync("liturgStorage.setItem", StorageKey, json);
    }
    catch
    {
      // Mantém o estado em memória caso o armazenamento do navegador esteja indisponível.
    }
  }
}
