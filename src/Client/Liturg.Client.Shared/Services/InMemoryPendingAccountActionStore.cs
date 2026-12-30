using Liturg.Client.Shared.Abstractions;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Implementação em memória de <see cref="IPendingAccountActionStore"/> (utilizada no Mobile e em testes).
/// </summary>
public sealed class InMemoryPendingAccountActionStore : IPendingAccountActionStore
{
  private PendingAccountAction? _current;

  /// <inheritdoc />
  public Task<PendingAccountAction?> LoadAsync() => Task.FromResult(_current);

  /// <inheritdoc />
  public Task SaveAsync(PendingAccountAction action)
  {
    _current = action;
    return Task.CompletedTask;
  }

  /// <inheritdoc />
  public Task ClearAsync()
  {
    _current = null;
    return Task.CompletedTask;
  }
}
