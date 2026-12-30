using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Audio.Domain.Entities;
using Liturg.Modules.Audio.Infrastructure.Persistence;
using Liturg.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Liturg.Tests.Integration.Audio;

/// <summary>
/// Testes de integração de persistência no schema <c>audio</c> e lock distribuído <c>sp_getapplock</c> contra SQL Server 2025.
/// </summary>
[Collection(nameof(SqlIntegrationCollection))]
public sealed class SqlAudioPersistenceAndLockTests(SqlServerFixture sqlServerFixture)
{
  [Fact]
  public async Task AudioDbContext_migrates_schema_enforces_unique_cache_key_and_records_usage()
  {
    await using var db = CreateDbContext();
    await db.Database.MigrateAsync();

    var trackRepo = new SqlAudioTrackRepository(db);
    var ledgerRepo = new SqlTtsUsageLedgerRepository(db);

    var now = DateTimeOffset.UtcNow;
    var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
      System.Text.Encoding.UTF8.GetBytes($"integration-{Guid.NewGuid()}"))).ToLowerInvariant();
    var resourceKey = $"bible:chapter:{Random.Shared.Next(10_000, 99_999)}";

    var track = AudioTrack.CreateGenerating(
      AudioTrackScope.BibleChapter,
      resourceKey,
      hash,
      "voice-int-1",
      AudioModule.DefaultModelId,
      "v1",
      $"bible/{resourceKey}.mp3",
      1420,
      now).Value;

    await trackRepo.AddAsync(track);

    var markReady = track.MarkReady(track.ObjectKey, 110, 880_000, now.AddSeconds(4));
    Assert.True(markReady.IsSuccess);
    await trackRepo.UpdateAsync(track);

    var found = await trackRepo.GetByCacheKeyAsync(track.CacheKey);
    Assert.NotNull(found);
    Assert.Equal(AudioTrackStatus.Ready, found!.Status);
    Assert.Equal(110, found.DurationSeconds);

    // Tenta inserir duplicata com exatamente a mesma chave determinística -> deve violar UX_AudioTracks_DeterministicCacheKey.
    await using var duplicateDb = CreateDbContext();
    var duplicateTrack = AudioTrack.CreateGenerating(
      AudioTrackScope.BibleChapter,
      resourceKey,
      hash,
      "voice-int-1",
      AudioModule.DefaultModelId,
      "v1",
      $"bible/{resourceKey}-dup.mp3",
      1420,
      now).Value;

    duplicateDb.AudioTracks.Add(duplicateTrack);
    await Assert.ThrowsAsync<DbUpdateException>(() => duplicateDb.SaveChangesAsync());

    // Valida ledger append-only (contagem diária por usuário + soma mensal de caracteres em cache miss).
    var userId = Guid.NewGuid();
    var missEvent = TtsUsageEvent.Create(
      userId,
      TtsTriggerSource.OnDemand,
      resourceKey,
      "ElevenLabs",
      AudioModule.DefaultModelId,
      "voice-int-1",
      1420,
      0.042m,
      cacheHit: false,
      now).Value;

    var hitEvent = TtsUsageEvent.Create(
      userId,
      TtsTriggerSource.OnDemand,
      resourceKey,
      "ElevenLabs",
      AudioModule.DefaultModelId,
      "voice-int-1",
      0,
      0m,
      cacheHit: true,
      now.AddSeconds(1)).Value;

    await ledgerRepo.RecordAsync(missEvent);
    await ledgerRepo.RecordAsync(hitEvent);

    var userCount = await ledgerRepo.CountUserOnDemandGenerationsAsync(userId, now.AddHours(-1));
    Assert.Equal(1, userCount);

    var synthesizedChars = await ledgerRepo.SumSynthesizedCharactersAsync(now.AddMinutes(-5), now.AddMinutes(5));
    Assert.True(synthesizedChars >= 1420);
  }

  [Fact]
  public async Task SqlAudioGenerationLock_serializes_concurrent_callers_and_times_out_when_held()
  {
    var config = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?>
      {
        ["ConnectionStrings:Liturg"] = sqlServerFixture.ConnectionString
      })
      .Build();

    var generationLock = new SqlAudioGenerationLock(config);
    var lockKey = $"single-flight:{Guid.NewGuid():N}";

    var firstAcquire = await generationLock.TryAcquireAsync(lockKey, TimeSpan.FromSeconds(5));
    Assert.True(firstAcquire.IsSuccess);

    await using (firstAcquire.Value)
    {
      // Enquanto o primeiro holder segura o lock, um segundo caller com timeout curto recebe LockTimeout.
      var blockedAcquire = await generationLock.TryAcquireAsync(lockKey, TimeSpan.FromMilliseconds(200));
      Assert.True(blockedAcquire.IsFailure);
      Assert.Equal(AudioErrors.LockTimeout.Code, blockedAcquire.Error.Code);
    }

    // Após o DisposeAsync do primeiro holder, novo caller adquire imediatamente.
    var secondAcquire = await generationLock.TryAcquireAsync(lockKey, TimeSpan.FromSeconds(5));
    Assert.True(secondAcquire.IsSuccess);
    await secondAcquire.Value.DisposeAsync();
  }

  private AudioDbContext CreateDbContext()
  {
    var options = new DbContextOptionsBuilder<AudioDbContext>()
      .UseSqlServer(sqlServerFixture.ConnectionString)
      .Options;
    return new AudioDbContext(options);
  }
}
