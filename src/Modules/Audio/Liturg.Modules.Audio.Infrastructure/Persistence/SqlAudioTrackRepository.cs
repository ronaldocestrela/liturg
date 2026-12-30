using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Audio.Domain.Contracts;
using Liturg.Modules.Audio.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Audio.Infrastructure.Persistence;

/// <summary>
/// Implementação SQL Server do repositório <see cref="IAudioTrackRepository"/> no schema <c>audio</c>.
/// </summary>
public sealed class SqlAudioTrackRepository(AudioDbContext dbContext) : IAudioTrackRepository
{
  /// <inheritdoc />
  public async Task<AudioTrack?> GetByCacheKeyAsync(
    AudioCacheKey cacheKey,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(cacheKey);

    // AsNoTracking garante leitura fresca do SQL Server no double-check após aquisição do lock single-flight.
    return await dbContext.AudioTracks
      .AsNoTracking()
      .FirstOrDefaultAsync(
        x => x.ResourceKey == cacheKey.ResourceKey
          && x.ContentHash == cacheKey.ContentHash
          && x.VoiceId == cacheKey.VoiceId
          && x.ModelId == cacheKey.ModelId
          && x.NormalizerVersion == cacheKey.NormalizerVersion,
        cancellationToken);
  }

  /// <inheritdoc />
  public async Task<AudioTrack?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
    await dbContext.AudioTracks.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

  /// <inheritdoc />
  public async Task<AudioTrack?> GetLatestReadyByResourceKeyAsync(
    string resourceKey,
    CancellationToken cancellationToken = default)
  {
    if (string.IsNullOrWhiteSpace(resourceKey))
    {
      return null;
    }

    var normalizedKey = resourceKey.Trim();
    return await dbContext.AudioTracks
      .AsNoTracking()
      .Where(x => x.ResourceKey == normalizedKey && x.Status == AudioTrackStatus.Ready)
      .OrderByDescending(x => x.CreatedAtUtc)
      .FirstOrDefaultAsync(cancellationToken);
  }

  /// <inheritdoc />
  public async Task AddAsync(AudioTrack track, CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(track);
    await dbContext.AudioTracks.AddAsync(track, cancellationToken);
    await dbContext.SaveChangesAsync(cancellationToken);
  }

  /// <inheritdoc />
  public async Task UpdateAsync(AudioTrack track, CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(track);
    dbContext.AudioTracks.Update(track);
    await dbContext.SaveChangesAsync(cancellationToken);
  }

  /// <inheritdoc />
  public async Task TouchLastAccessedAsync(
    Guid trackId,
    DateTimeOffset accessedAtUtc,
    CancellationToken cancellationToken = default)
  {
    await dbContext.AudioTracks
      .Where(x => x.Id == trackId)
      .ExecuteUpdateAsync(
        setters => setters.SetProperty(x => x.LastAccessedAtUtc, accessedAtUtc),
        cancellationToken);
  }
}
