using Microsoft.JSInterop;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Simula <c>liturgStorage</c> em memória para testes do cache de liturgia.
/// </summary>
public sealed class FakeLiturgStorageJsRuntime : IJSRuntime
{
  private readonly Dictionary<string, string> _items = new(StringComparer.Ordinal);

  /// <inheritdoc />
  public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
    InvokeAsync<TValue>(identifier, CancellationToken.None, args);

  /// <inheritdoc />
  public ValueTask<TValue> InvokeAsync<TValue>(
    string identifier,
    CancellationToken cancellationToken,
    object?[]? args)
  {
    if (identifier == "liturgStorage.getItem" && args is [ { } keyArg ])
    {
      var key = keyArg.ToString() ?? string.Empty;
      if (!_items.TryGetValue(key, out var value))
      {
        return ValueTask.FromResult<TValue>(default!);
      }

      return ValueTask.FromResult((TValue)(object)value);
    }

    if (identifier == "liturgStorage.setItem" && args is [ { } keyArg2, { } valueArg ])
    {
      var key = keyArg2.ToString() ?? string.Empty;
      _items[key] = valueArg.ToString() ?? string.Empty;
      return ValueTask.FromResult(default(TValue)!);
    }

    if (identifier == "liturgStorage.removeItem" && args is [ { } keyArg3 ])
    {
      _items.Remove(keyArg3.ToString() ?? string.Empty);
      return ValueTask.FromResult(default(TValue)!);
    }

    throw new InvalidOperationException($"JS não configurado: {identifier}");
  }
}