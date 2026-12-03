using System.Text.Json;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Microsoft.JSInterop;

namespace Liturg.Web.Client.Services;

/// <summary>
/// Cache da liturgia ao vivo no <c>localStorage</c> do navegador.
/// </summary>
public sealed class LocalStorageLiturgyDayCache(IJSRuntime js) : ILiturgyDayCache
{
  private const string KeyPrefix = "liturg.liturgy.day.";

  private static readonly JsonSerializerOptions JsonOptions = new()
  {
    PropertyNameCaseInsensitive = true
  };

  /// <inheritdoc />
  public async Task<LiturgyDayJson?> TryGetLiveAsync(DateOnly date, CancellationToken cancellationToken)
  {
    try
    {
      var key = KeyPrefix + date.ToString("yyyy-MM-dd");
      var json = await js.InvokeAsync<string?>("liturgStorage.getItem", cancellationToken, key);
      if (string.IsNullOrWhiteSpace(json))
      {
        return null;
      }

      var document = JsonSerializer.Deserialize<LiturgyDayJson>(json, JsonOptions);
      if (document is null
          || !string.Equals(document.Origin, "AoVivo", StringComparison.OrdinalIgnoreCase))
      {
        return null;
      }

      return document;
    }
    catch
    {
      return null;
    }
  }

  /// <inheritdoc />
  public async Task SaveLiveAsync(LiturgyDayJson json, CancellationToken cancellationToken)
  {
    if (!string.Equals(json.Origin, "AoVivo", StringComparison.OrdinalIgnoreCase))
    {
      return;
    }

    try
    {
      var key = KeyPrefix + json.DateKey;
      var serialized = JsonSerializer.Serialize(json, JsonOptions);
      await js.InvokeVoidAsync("liturgStorage.setItem", cancellationToken, key, serialized);
    }
    catch
    {
      // localStorage indisponível — ignora gravação.
    }
  }
}