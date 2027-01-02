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
  public async Task<AudioTrack?> GetReadyByResourceAndIdentityAsync(
    string resourceKey,
    string voiceId,
    string modelId,
    string normalizerVersion,
    CancellationToken cancellationToken = default)
  {
    if (string.IsNullOrWhiteSpace(resourceKey)
      || string.IsNullOrWhiteSpace(voiceId)
      || string.IsNullOrWhiteSpace(modelId)
      || string.IsNullOrWhiteSpace(normalizerVersion))
    {
      return null;
    }

    var normalizedKey = resourceKey.Trim();
    var normalizedVoice = voiceId.Trim();
    var normalizedModel = modelId.Trim();
    var normalizedVersion = normalizerVersion.Trim();

    return await dbContext.AudioTracks
      .AsNoTracking()
      .Where(x => x.ResourceKey == normalizedKey
        && x.VoiceId == normalizedVoice
        && x.ModelId == normalizedModel
        && x.NormalizerVersion == normalizedVersion
        && x.Status == AudioTrackStatus.Ready)
      .OrderByDescending(x => x.CreatedAtUtc)
      .FirstOrDefaultAsync(cancellationToken);
  }

  /// <inheritdoc />
  public async Task DeleteAsync(Guid trackId, CancellationToken cancellationToken = default)
  {
    await dbContext.AudioTracks
      .Where(x => x.Id == trackId)
      .ExecuteDeleteAsync(cancellationToken);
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

  /// <inheritdoc />
  public async Task<AudioTrackCacheSummary> GetCacheSummaryAsync(
    string todayLiturgyPrefix,
    CancellationToken cancellationToken = default)
  {
    var prefix = string.IsNullOrWhiteSpace(todayLiturgyPrefix) ? string.Empty : todayLiturgyPrefix.Trim();

    var readyByScope = await dbContext.AudioTracks
      .AsNoTracking()
      .Where(x => x.Status == AudioTrackStatus.Ready)
      .GroupBy(x => x.Scope)
      .Select(g => new
      {
        Scope = g.Key,
        Count = g.Count(),
        TotalBytes = g.Sum(x => x.FileSizeBytes)
      })
      .ToListAsync(cancellationToken);

    var liturgyReady = readyByScope.FirstOrDefault(x => x.Scope == AudioTrackScope.LiturgySection)?.Count ?? 0;
    var bibleReady = readyByScope.FirstOrDefault(x => x.Scope == AudioTrackScope.BibleChapter)?.Count ?? 0;
    var sampleReady = readyByScope.FirstOrDefault(x => x.Scope == AudioTrackScope.FreeSample)?.Count ?? 0;
    var totalBytes = readyByScope.Sum(x => x.TotalBytes);

    var failedCount = await dbContext.AudioTracks
      .AsNoTracking()
      .CountAsync(x => x.Status == AudioTrackStatus.Failed, cancellationToken);

    List<string> todaySections = [];
    if (prefix.Length > 0)
    {
      var todayKeys = await dbContext.AudioTracks
        .AsNoTracking()
        .Where(x => x.Scope == AudioTrackScope.LiturgySection
          && x.Status == AudioTrackStatus.Ready
          && x.ResourceKey.StartsWith(prefix))
        .Select(x => x.ResourceKey)
        .Distinct()
        .ToListAsync(cancellationToken);

      todaySections = todayKeys
        .Select(k => k.Length > prefix.Length ? k[prefix.Length..] : k)
        .OrderBy(s => s, StringComparer.Ordinal)
        .ToList();
    }

    return new AudioTrackCacheSummary(
      LiturgyReadyCount: liturgyReady,
      BibleReadyCount: bibleReady,
      FreeSampleReadyCount: sampleReady,
      FailedCount: failedCount,
      TotalFileSizeBytes: totalBytes,
      TodayLiturgySections: Array.AsReadOnly(todaySections.ToArray()));
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<AudioTrackSummaryItem>> ListRecentAsync(
    int limit,
    CancellationToken cancellationToken = default)
  {
    var safeLimit = Math.Clamp(limit, 1, 100);

    var items = await dbContext.AudioTracks
      .AsNoTracking()
      .OrderByDescending(x => x.Status == AudioTrackStatus.Failed)
      .ThenByDescending(x => x.LastAccessedAtUtc)
      .Take(safeLimit)
      .Select(x => new AudioTrackSummaryItem(
        x.Id,
        x.Scope,
        x.ResourceKey,
        x.Status,
        x.CharacterCount,
        x.FileSizeBytes,
        x.DurationSeconds,
        x.ErrorMessage,
        x.CreatedAtUtc,
        x.LastAccessedAtUtc))
      .ToListAsync(cancellationToken);

    return Array.AsReadOnly(items.ToArray());
  }
}
