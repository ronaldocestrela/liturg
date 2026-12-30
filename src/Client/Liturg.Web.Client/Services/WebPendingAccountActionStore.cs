using System.Text.Json;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Microsoft.JSInterop;

namespace Liturg.Web.Client.Services;

/// <summary>
/// Persiste a ação devocional pendente em <c>sessionStorage</c> para sobreviver a fluxos de login social.
/// </summary>
public sealed class WebPendingAccountActionStore(IJSRuntime js) : IPendingAccountActionStore
{
  private const string StorageKey = "liturg.pending.account.action";

  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  /// <inheritdoc />
  public async Task<PendingAccountAction?> LoadAsync()
  {
    try
    {
      var raw = await js.InvokeAsync<string?>("sessionStorage.getItem", StorageKey);
      if (string.IsNullOrWhiteSpace(raw))
      {
        return null;
      }

      return JsonSerializer.Deserialize<PendingAccountAction>(raw, JsonOptions);
    }
    catch (Exception ex) when (ex is JSException or JsonException or InvalidOperationException)
    {
      return null;
    }
  }

  /// <inheritdoc />
  public async Task SaveAsync(PendingAccountAction action)
  {
    try
    {
      var raw = JsonSerializer.Serialize(action, JsonOptions);
      await js.InvokeVoidAsync("sessionStorage.setItem", StorageKey, raw);
    }
    catch (Exception ex) when (ex is JSException or InvalidOperationException)
    {
      // Em pré-renderização ou ambientes sem sessionStorage, a ação permanece apenas em memória no coordenador.
    }
  }

  /// <inheritdoc />
  public async Task ClearAsync()
  {
    try
    {
      await js.InvokeVoidAsync("sessionStorage.removeItem", StorageKey);
    }
    catch (Exception ex) when (ex is JSException or InvalidOperationException)
    {
      // Ignorado quando sessionStorage não está disponível.
    }
  }
}
