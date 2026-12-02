using System.Collections.Concurrent;
using Liturg.Client.Shared.ApiContracts;

namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Cache em memória para testes unitários.
/// </summary>
public sealed class InMemoryLiturgyDayCache : ILiturgyDayCache
{
  private readonly ConcurrentDictionary<string, LiturgyDayJson> _days = new();

  /// <inheritdoc />
  public Task<LiturgyDayJson?> TryGetLiveAsync(DateOnly date, CancellationToken cancellationToken)
  {
    _days.TryGetValue(date.ToString("yyyy-MM-dd"), out var json);
    return Task.FromResult(json);
  }

  /// <inheritdoc />
  public Task SaveLiveAsync(LiturgyDayJson json, CancellationToken cancellationToken)
  {
    _days[json.DateKey] = json;
    return Task.CompletedTask;
  }
}