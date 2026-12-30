using Liturg.Modules.Audio.Application.Commands;
using Liturg.Modules.Audio.Application.Contracts;
using Liturg.Modules.Audio.Application.Queries;
using Liturg.Modules.Audio.Application.Services;
using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Audio.Domain.Entities;
using Liturg.Modules.Audio.Domain.Normalization;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Audio;

/// <summary>
/// Testes unitários dos casos de uso operacionais de Backoffice do módulo <c>Audio</c> (Fase 5):
/// <see cref="GetAudioBackofficeMetricsQuery"/> e <see cref="RegenerateAudioTrackCommand"/>.
/// </summary>
public sealed class AudioBackofficeUseCasesTests
{
  private static readonly DateTimeOffset FixedNowUtc = new(2026, 12, 30, 14, 0, 0, TimeSpan.Zero); // 11:00 Brasília

  /// <summary>
  /// Garante que GetAudioBackofficeMetricsQuery consolida contagens por escopo, taxa de cache hit,
  /// percentual do orçamento mensal e status "Pronto" quando as seções mínimas da Liturgia de hoje estão cacheadas.
  /// </summary>
  [Fact]
  public async Task Metrics_query_computes_cache_hit_rate_budget_usage_and_today_prewarm_status()
  {
    var tracks = new AudioTrackOrchestratorTests.InMemoryTrackRepository();
    var ledger = new AudioTrackOrchestratorTests.InMemoryUsageLedger();
    var settings = new AudioTrackOrchestratorTests.FakeAudioSettings { MonthlyCharacterBudget = 10_000 };
    var time = new AudioTrackOrchestratorTests.FixedTimeProvider(FixedNowUtc);

    await SeedReadyTrackAsync(tracks, AudioTrackScope.LiturgySection, "liturgy:2026-12-30:first-reading", 800, 120_000);
    await SeedReadyTrackAsync(tracks, AudioTrackScope.LiturgySection, "liturgy:2026-12-30:psalm", 500, 80_000);
    await SeedReadyTrackAsync(tracks, AudioTrackScope.LiturgySection, "liturgy:2026-12-30:gospel", 1200, 200_000);
    await SeedReadyTrackAsync(tracks, AudioTrackScope.BibleChapter, "bible:chapter:1", 2500, 350_000);
    await SeedReadyTrackAsync(tracks, AudioTrackScope.FreeSample, "sample:default", 0, 90_000);

    var failed = AudioTrack.CreateGenerating(
      AudioTrackScope.BibleChapter,
      "bible:chapter:2",
      new string('f', 64),
      settings.VoiceId,
      settings.ModelId,
      LiturgicalTextNormalizer.CurrentVersion,
      "bible/bible/chapter/2/ffffffffffffffff.mp3",
      1800,
      FixedNowUtc.AddMinutes(-10)).Value;
    failed.MarkFailed("Timeout ElevenLabs", FixedNowUtc.AddMinutes(-9));
    await tracks.AddAsync(failed);

    // 3 cache hits + 1 cache miss no mês corrente (75% hit rate; 2500/10000 = 25% do orçamento)
    await ledger.RecordAsync(TtsUsageEvent.Create(
      null, TtsTriggerSource.DailyJob, "liturgy:2026-12-30:gospel", "ElevenLabs", settings.ModelId, settings.VoiceId,
      2500, 0.55m, cacheHit: false, FixedNowUtc.AddHours(-8)).Value);

    for (var i = 0; i < 3; i++)
    {
      await ledger.RecordAsync(TtsUsageEvent.Create(
        Guid.NewGuid(), TtsTriggerSource.OnDemand, "liturgy:2026-12-30:gospel", "ElevenLabs", settings.ModelId, settings.VoiceId,
        0, 0m, cacheHit: true, FixedNowUtc.AddMinutes(-5 + i)).Value);
    }

    var query = new GetAudioBackofficeMetricsQuery(tracks, ledger, settings, time);
    var result = await query.ExecuteAsync();

    Assert.True(result.IsSuccess);
    var dto = result.Value;
    Assert.Equal(3, dto.LiturgyReadyTracks);
    Assert.Equal(1, dto.BibleReadyTracks);
    Assert.Equal(1, dto.FreeSampleReadyTracks);
    Assert.Equal(1, dto.FailedTracks);
    Assert.Equal(840_000, dto.TotalCachedBytes);
    Assert.Equal(2500, dto.MonthlySynthesizedCharacters);
    Assert.Equal(10_000, dto.MonthlyCharacterBudget);
    Assert.Equal(25d, dto.MonthlyBudgetUsagePercent);
    Assert.Equal(0.55m, dto.MonthlyEstimatedCostUsd);
    Assert.Equal(4, dto.MonthlyTotalRequests);
    Assert.Equal(3, dto.MonthlyCacheHits);
    Assert.Equal(1, dto.MonthlyCacheMisses);
    Assert.Equal(75d, dto.CacheHitRatePercent);
    Assert.Equal("2026-12-30", dto.TodayDateKey);
    Assert.Equal("Pronto", dto.TodayPrewarmStatus);
    Assert.Equal(3, dto.TodayLiturgyReadyTracks);
    Assert.Equal(FixedNowUtc.AddHours(-8), dto.LastDailyPrewarmAtUtc);
    Assert.Equal("bible:chapter:2", dto.RecentTracks[0].ResourceKey); // falhas têm prioridade na ordenação
  }

  /// <summary>
  /// Garante que RegenerateAudioTrackCommand invalida o objeto anterior, chama ElevenLabs novamente
  /// e registra TtsTriggerSource.BackofficeRegenerate no ledger para seção litúrgica e capítulo bíblico.
  /// </summary>
  [Fact]
  public async Task Regenerate_command_resynthesizes_liturgy_and_bible_tracks_and_records_backoffice_trigger()
  {
    var normalizer = new LiturgicalTextNormalizer();
    var tracks = new AudioTrackOrchestratorTests.InMemoryTrackRepository();
    var ledger = new AudioTrackOrchestratorTests.InMemoryUsageLedger();
    var genLock = new AudioTrackOrchestratorTests.CountingGenerationLock();
    var tts = new AudioTrackOrchestratorTests.CountingTtsProvider();
    var storage = new AudioTrackOrchestratorTests.InMemoryObjectStorage();
    var settings = new AudioTrackOrchestratorTests.FakeAudioSettings();
    var time = new AudioTrackOrchestratorTests.FixedTimeProvider(FixedNowUtc);

    var orchestrator = new AudioTrackOrchestrator(normalizer, tracks, ledger, genLock, tts, storage, settings, time);
    var liturgySource = new FakeLiturgySource();
    var bibleSource = new FakeBibleSource();
    var command = new RegenerateAudioTrackCommand(liturgySource, bibleSource, normalizer, orchestrator);

    var operatorId = Guid.NewGuid();

    // 1. Pré-popula o Evangelho via query normal (1ª síntese)
    var playlistQuery = new GetLiturgyWordAudioPlaylistQuery(liturgySource, normalizer, orchestrator);
    var initial = await playlistQuery.ExecuteAsync(new DateOnly(2026, 12, 30), Guid.NewGuid());
    Assert.True(initial.IsSuccess);
    var callsBefore = tts.SynthesizeCalls;

    // 2. Re-gera apenas o Evangelho via Backoffice
    var regenGospel = await command.ExecuteAsync("liturgy:2026-12-30:gospel", operatorId, forceRefreshLiturgy: true);
    Assert.True(regenGospel.IsSuccess);
    Assert.False(regenGospel.Value.CacheHit);
    Assert.Equal("liturgy:2026-12-30:gospel", regenGospel.Value.ResourceKey);
    Assert.Equal(callsBefore + 1, tts.SynthesizeCalls);
    Assert.Contains(ledger.Events, e => e.TriggerSource == TtsTriggerSource.BackofficeRegenerate && e.UserId == operatorId && !e.CacheHit);

    // 3. Re-gera capítulo bíblico 1 via Backoffice
    var regenBible = await command.ExecuteAsync("bible:chapter:1", operatorId);
    Assert.True(regenBible.IsSuccess);
    Assert.False(regenBible.Value.CacheHit);
    Assert.Equal("bible:chapter:1", regenBible.Value.ResourceKey);
    Assert.Equal(callsBefore + 2, tts.SynthesizeCalls);
  }

  /// <summary>
  /// Garante que chaves inválidas, amostra fixa gratuita ou orçamento mensal esgotado retornam falhas tipadas via Result.
  /// </summary>
  [Theory]
  [InlineData("")]
  [InlineData("sample:default")]
  [InlineData("liturgy:2026-12-30:unknown")]
  [InlineData("bible:chapter:9999")]
  public async Task Regenerate_command_rejects_invalid_or_unsupported_resource_keys(string resourceKey)
  {
    var normalizer = new LiturgicalTextNormalizer();
    var orchestrator = new AudioTrackOrchestrator(
      normalizer,
      new AudioTrackOrchestratorTests.InMemoryTrackRepository(),
      new AudioTrackOrchestratorTests.InMemoryUsageLedger(),
      new AudioTrackOrchestratorTests.CountingGenerationLock(),
      new AudioTrackOrchestratorTests.CountingTtsProvider(),
      new AudioTrackOrchestratorTests.InMemoryObjectStorage(),
      new AudioTrackOrchestratorTests.FakeAudioSettings(),
      new AudioTrackOrchestratorTests.FixedTimeProvider(FixedNowUtc));

    var command = new RegenerateAudioTrackCommand(new FakeLiturgySource(), new FakeBibleSource(), normalizer, orchestrator);
    var result = await command.ExecuteAsync(resourceKey, Guid.NewGuid());

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.Validation, result.Error.ErrorType);
  }

  private static async Task SeedReadyTrackAsync(
    AudioTrackOrchestratorTests.InMemoryTrackRepository repo,
    AudioTrackScope scope,
    string resourceKey,
    int chars,
    long bytes)
  {
    var hash = new string((char)('a' + (repo.AllTracks.Count % 6)), 64);
    var track = AudioTrack.CreateGenerating(
      scope,
      resourceKey,
      hash,
      "voice-liturg-test",
      AudioModule.DefaultModelId,
      LiturgicalTextNormalizer.CurrentVersion,
      $"audio/{resourceKey.Replace(':', '/')}.mp3",
      chars,
      FixedNowUtc.AddHours(-2)).Value;
    track.MarkReady(track.ObjectKey, 60, bytes, FixedNowUtc.AddHours(-1));
    await repo.AddAsync(track);
  }

  private sealed class FakeLiturgySource : ILiturgyAudioSource
  {
    public Task<Result<LiturgyWordAudioSource>> GetLiturgyWordAsync(
      DateOnly date,
      bool forceRefresh = false,
      CancellationToken cancellationToken = default)
    {
      return Task.FromResult(Result.Success(new LiturgyWordAudioSource(
        Date: date,
        CelebrationTitle: "Sexto Dia na Oitava do Natal",
        FirstReading: new LiturgyReadingAudioInput(LiturgyAudioSectionKind.FirstReading, "1Jo 2,12-17", "Não ameis o mundo", "Filhinhos, eu vos escrevo porque vossos pecados foram perdoados."),
        Psalm: new LiturgyPsalmAudioInput("Sl 95", "Alegre-se o céu e exulte a terra!", "Cantai ao Senhor um canto novo."),
        SecondReading: null,
        Gospel: new LiturgyReadingAudioInput(LiturgyAudioSectionKind.Gospel, "Lc 2,36-40", "A profetisa Ana", "Naquele tempo, havia uma profetisa chamada Ana."))));
    }
  }

  private sealed class FakeBibleSource : IBibleAudioSource
  {
    public Task<Result<BibleChapterAudioSource>> GetChapterAsync(int canonicalIndex, CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(new BibleChapterAudioSource(
        CanonicalIndex: canonicalIndex,
        BookAbbreviation: "Gn",
        BookName: "Gênesis",
        ChapterNumber: canonicalIndex,
        Verses: ["No princípio, Deus criou o céu e a terra."])));

    public Task<Result<BibleDayAudioSource>> GetUserDayAsync(Guid userId, int dayNumber, CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Failure<BibleDayAudioSource>(AudioErrors.TrackNotFound));

    public Task<Result<IReadOnlyList<int>>> GetStandardPlanChaptersForDaysAsync(
      int fromDay,
      int toDay,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success<IReadOnlyList<int>>([1]));
  }
}
