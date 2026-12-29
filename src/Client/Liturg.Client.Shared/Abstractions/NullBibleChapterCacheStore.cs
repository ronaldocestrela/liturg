using Liturg.Client.Shared.ApiContracts;

namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Implementação sem efeito de <see cref="IBibleChapterCacheStore"/> utilizada durante pré-renderização SSR no servidor Web.
/// </summary>
public sealed class NullBibleChapterCacheStore : IBibleChapterCacheStore
{
  /// <inheritdoc />
  public int MaxCachedChapters => 0;

  /// <inheritdoc />
  public int PreloadDaysAhead => 0;

  /// <inheritdoc />
  public Task<BibleChapterTextJson?> TryGetAsync(int canonicalIndex, CancellationToken ct = default) =>
    Task.FromResult<BibleChapterTextJson?>(null);

  /// <inheritdoc />
  public Task SaveAsync(BibleChapterTextJson chapter, CancellationToken ct = default) =>
    Task.CompletedTask;

  /// <inheritdoc />
  public Task SaveManyAsync(IEnumerable<BibleChapterTextJson> chapters, CancellationToken ct = default) =>
    Task.CompletedTask;

  /// <inheritdoc />
  public Task<bool> ContainsAsync(int canonicalIndex, CancellationToken ct = default) =>
    Task.FromResult(false);
}
