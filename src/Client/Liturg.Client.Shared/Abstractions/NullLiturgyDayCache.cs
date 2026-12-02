using Liturg.Client.Shared.ApiContracts;

namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Cache de liturgia vazio (cliente Web sem persistência de liturgia).
/// </summary>
public sealed class NullLiturgyDayCache : ILiturgyDayCache
{
  /// <inheritdoc />
  public Task<LiturgyDayJson?> TryGetLiveAsync(DateOnly date, CancellationToken cancellationToken) =>
    Task.FromResult<LiturgyDayJson?>(null);

  /// <inheritdoc />
  public Task SaveLiveAsync(LiturgyDayJson json, CancellationToken cancellationToken) =>
    Task.CompletedTask;
}