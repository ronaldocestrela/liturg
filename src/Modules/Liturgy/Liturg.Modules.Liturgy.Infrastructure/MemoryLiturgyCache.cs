using System.Collections.Concurrent;
using Liturg.Modules.Liturgy.Application;
using Liturg.Modules.Liturgy.Domain;

namespace Liturg.Modules.Liturgy.Infrastructure;

/// <summary>
/// Cache em memória por chave <c>yyyy-MM-dd</c>.
/// </summary>
public sealed class MemoryLiturgyCache : ILiturgyDayCache
{
  private readonly ConcurrentDictionary<string, DailyLiturgy> _items = new();

  /// <inheritdoc />
  public bool TryGet(string dateKey, out DailyLiturgy liturgy) =>
    _items.TryGetValue(dateKey, out liturgy!);

  /// <inheritdoc />
  public void Set(string dateKey, DailyLiturgy liturgy) => _items[dateKey] = liturgy;
}