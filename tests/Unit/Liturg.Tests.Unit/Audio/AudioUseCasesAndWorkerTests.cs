using Liturg.Modules.Audio.Application.Commands;
using Liturg.Modules.Audio.Application.Contracts;
using Liturg.Modules.Audio.Application.Queries;
using Liturg.Modules.Audio.Application.Services;
using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Audio.Domain.Normalization;
using Liturg.Modules.Audio.Infrastructure.Workers;
using Liturg.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using static Liturg.Tests.Unit.Audio.AudioTrackOrchestratorTests;

namespace Liturg.Tests.Unit.Audio;

/// <summary>
/// Testes unitários dos casos de uso da Fase 2 (Liturgia, Bíblia, Amostra Gratuita, Prewarm e Worker Diário).
/// </summary>
public sealed class AudioUseCasesAndWorkerTests
{
  private static readonly DateTimeOffset FixedNow = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

  /// <summary>
  /// Garante que a playlist da Liturgia da Palavra retorna 3 faixas em dias feriais e 4 faixas quando há Segunda Leitura.
  /// </summary>
  [Theory]
  [InlineData(false, 3)]
  [InlineData(true, 4)]
  public async Task Liturgy_playlist_query_returns_expected_sections_in_order(bool includeSecondReading, int expectedCount)
  {
    var (orchestrator, _, _, tts, _) = CreateOrchestrator();
    var liturgySource = new FakeLiturgyAudioSource(includeSecondReading);
    var query = new GetLiturgyWordAudioPlaylistQuery(liturgySource, new LiturgicalTextNormalizer(), orchestrator);

    var result = await query.ExecuteAsync(new DateOnly(2026, 12, 30), Guid.NewGuid());

    Assert.True(result.IsSuccess);
    Assert.Equal("2026-12-30", result.Value.DateKey);
    Assert.Equal(expectedCount, result.Value.Tracks.Count);
    Assert.Equal("FirstReading", result.Value.Tracks[0].SectionKey);
    Assert.Equal("Psalm", result.Value.Tracks[1].SectionKey);
    if (includeSecondReading)
    {
      Assert.Equal("SecondReading", result.Value.Tracks[2].SectionKey);
      Assert.Equal("Gospel", result.Value.Tracks[3].SectionKey);
    }
    else
    {
      Assert.Equal("Gospel", result.Value.Tracks[2].SectionKey);
    }

    Assert.Equal(expectedCount, tts.SynthesizeCalls);
  }

  /// <summary>
  /// Garante que a playlist da Liturgia não sintetiza áudio quando a fonte retornada é CatalogoOffline e não há cache.
  /// </summary>
  [Fact]
  public async Task Liturgy_playlist_query_refuses_to_synthesize_offline_fallback_when_not_cached()
  {
    var (orchestrator, _, _, tts, _) = CreateOrchestrator();
    var liturgySource = new FakeLiturgyAudioSource(includeSecondReading: false, isLiveOrigin: false);
    var query = new GetLiturgyWordAudioPlaylistQuery(liturgySource, new LiturgicalTextNormalizer(), orchestrator);

    var result = await query.ExecuteAsync(new DateOnly(2026, 12, 30), Guid.NewGuid());

    Assert.True(result.IsFailure);
    Assert.Equal(AudioErrors.LiturgyLiveUnavailable.Code, result.Error.Code);
    Assert.Equal(0, tts.SynthesizeCalls);
  }

  /// <summary>
  /// Garante que, uma vez cacheadas as faixas da Liturgia AoVivo, elas continuam sendo servidas mesmo que a fonte
  /// externa fique indisponível (CatalogoOffline) ou que o prewarm rode novamente no dia seguinte.
  /// </summary>
  [Fact]
  public async Task Liturgy_playlist_serves_cached_tracks_when_source_falls_back_and_prewarm_is_idempotent()
  {
    var (orchestrator, repo, _, tts, _) = CreateOrchestrator();
    var liturgySource = new MutableLiturgyAudioSource(isLiveOrigin: true, gospelSuffix: "Versão D-1.");
    var query = new GetLiturgyWordAudioPlaylistQuery(liturgySource, new LiturgicalTextNormalizer(), orchestrator);
    var prewarm = new PrewarmLiturgyWordAudioCommand(query, orchestrator);
    var date = new DateOnly(2026, 12, 30);

    // 1. Prewarm em D-1 sintetiza 3 faixas AoVivo.
    var firstRun = await prewarm.ExecuteAsync([date]);
    Assert.True(firstRun.IsSuccess);
    Assert.Equal(3, firstRun.Value.SynthesizedCount);
    Assert.Equal(0, firstRun.Value.CacheHits);
    Assert.Equal(3, tts.SynthesizeCalls);

    // 2. Prewarm em D com microvariação textual deve ser 100% cache hit (zero novas sínteses).
    liturgySource.GospelSuffix = "Versão D com ajuste editorial.";
    var secondRun = await prewarm.ExecuteAsync([date]);
    Assert.True(secondRun.IsSuccess);
    Assert.Equal(0, secondRun.Value.SynthesizedCount);
    Assert.Equal(3, secondRun.Value.CacheHits);
    Assert.Equal(3, tts.SynthesizeCalls);

    // 3. Mesmo se a API externa cair para CatalogoOffline, assinantes continuam recebendo as faixas cacheadas.
    liturgySource.IsLiveOrigin = false;
    var userPlay = await query.ExecuteAsync(date, Guid.NewGuid());
    Assert.True(userPlay.IsSuccess);
    Assert.Equal(3, userPlay.Value.Tracks.Count);
    Assert.All(userPlay.Value.Tracks, t => Assert.True(t.CacheHit));
    Assert.Equal(3, tts.SynthesizeCalls);
    Assert.Equal(3, repo.AllTracks.Count);
  }

  /// <summary>
  /// Garante que o modo --dry-run do PrewarmBibleAudioCommand não chama ElevenLabs nem MinIO e calcula caracteres/custo.
  /// </summary>
  [Fact]
  public async Task Prewarm_bible_audio_dry_run_estimates_characters_and_cost_without_synthesizing()
  {
    var (orchestrator, _, _, tts, storage) = CreateOrchestrator();
    var bibleSource = new FakeBibleAudioSource();
    var normalizer = new LiturgicalTextNormalizer();
    var chapterQuery = new GetBibleChapterAudioQuery(bibleSource, normalizer, orchestrator);
    var command = new PrewarmBibleAudioCommand(bibleSource, normalizer, orchestrator, chapterQuery);

    var dryRun = await command.ExecuteAsync([1, 2], dryRun: true, maxConcurrency: 2);

    Assert.True(dryRun.IsSuccess);
    Assert.True(dryRun.Value.DryRun);
    Assert.Equal(2, dryRun.Value.TotalItems);
    Assert.Equal(0, dryRun.Value.SynthesizedCount);
    Assert.Equal(0, dryRun.Value.CacheHits);
    Assert.True(dryRun.Value.TotalCharacters > 0);
    Assert.True(dryRun.Value.EstimatedCostUsd > 0m);
    Assert.Equal(0, tts.SynthesizeCalls);
    Assert.Empty(storage.UploadedKeys);

    // Execução real sintetiza 2 capítulos; reexecução é 100% cache hit.
    var realRun = await command.ExecuteAsync([1, 2], dryRun: false, maxConcurrency: 2);
    Assert.True(realRun.IsSuccess);
    Assert.Equal(2, realRun.Value.SynthesizedCount);
    Assert.Equal(2, tts.SynthesizeCalls);

    var secondRun = await command.ExecuteAsync([1, 2], dryRun: false, maxConcurrency: 2);
    Assert.True(secondRun.IsSuccess);
    Assert.Equal(2, secondRun.Value.CacheHits);
    Assert.Equal(0, secondRun.Value.SynthesizedCount);
    Assert.Equal(2, tts.SynthesizeCalls);
  }

  /// <summary>
  /// Garante que o upload e a consulta da amostra fixa gratuita funcionam ponta a ponta no domínio/aplicação.
  /// </summary>
  [Fact]
  public async Task Upload_and_get_free_voice_sample_succeeds_and_returns_presigned_url()
  {
    var repo = new InMemoryTrackRepository();
    var storage = new InMemoryObjectStorage();
    var settings = new FakeAudioSettings();
    var uploadCommand = new UploadFreeVoiceSampleCommand(
      repo,
      storage,
      new FakeDurationCalculator(15),
      settings,
      new FixedTimeProvider(FixedNow));
    var getQuery = new GetFreeVoiceSampleQuery(repo, storage);

    var beforeUpload = await getQuery.ExecuteAsync();
    Assert.True(beforeUpload.IsFailure);
    Assert.Equal(AudioErrors.FreeSampleNotConfigured.Code, beforeUpload.Error.Code);

    var uploaded = await uploadCommand.ExecuteAsync([0xFF, 0xFB, 0x50, 0x00, 0xAA, 0xBB]);
    Assert.True(uploaded.IsSuccess);
    Assert.Equal(15, uploaded.Value.DurationSeconds);

    var fetched = await getQuery.ExecuteAsync();
    Assert.True(fetched.IsSuccess);
    Assert.Equal(uploaded.Value.TrackId, fetched.Value.TrackId);
    Assert.Equal(15, fetched.Value.DurationSeconds);
    Assert.Contains("samples/default/", fetched.Value.AudioUrl);
  }

  /// <summary>
  /// Garante que a playlist de um dia do Desafio Bíblico resolve múltiplos capítulos em paralelo quando há
  /// <see cref="IServiceScopeFactory"/> disponível, preservando a ordem canônica dos capítulos.
  /// </summary>
  [Fact]
  public async Task Bible_day_playlist_query_resolves_chapters_in_parallel_preserving_canonical_order()
  {
    var (orchestrator, _, _, tts, _) = CreateOrchestrator();
    var bibleSource = new FakeBibleAudioSource();
    var normalizer = new LiturgicalTextNormalizer();
    var chapterQuery = new GetBibleChapterAudioQuery(bibleSource, normalizer, orchestrator);

    var services = new ServiceCollection();
    services.AddScoped(_ => chapterQuery);
    await using var provider = services.BuildServiceProvider();

    var dayQuery = new GetBibleDayAudioPlaylistQuery(
      bibleSource,
      chapterQuery,
      provider.GetRequiredService<IServiceScopeFactory>());

    var result = await dayQuery.ExecuteAsync(Guid.NewGuid(), dayNumber: 1);

    Assert.True(result.IsSuccess);
    Assert.Equal(1, result.Value.DayNumber);
    Assert.Equal(2, result.Value.Tracks.Count);
    Assert.Equal("bible:chapter:1", result.Value.Tracks[0].ResourceKey);
    Assert.Equal("bible:chapter:2", result.Value.Tracks[1].ResourceKey);
    Assert.Equal(2, tts.SynthesizeCalls);
  }

  /// <summary>
  /// Garante o cálculo determinístico do próximo disparo do worker diário às 03:00 horário de Brasília (UTC-3).
  /// </summary>
  [Fact]
  public void Daily_prewarm_worker_computes_next_0300_brasilia_run_correctly()
  {
    // 02:00 BRT = 05:00 UTC -> próximo disparo no mesmo dia às 03:00 BRT = 06:00 UTC.
    var beforeTarget = new DateTimeOffset(2026, 12, 30, 5, 0, 0, TimeSpan.Zero);
    var nextSameDay = DailyLiturgyAudioPrewarmWorker.ComputeNextRunUtc(beforeTarget, "03:00");
    Assert.Equal(new DateTimeOffset(2026, 12, 30, 6, 0, 0, TimeSpan.Zero), nextSameDay);

    // 04:00 BRT = 07:00 UTC -> próximo disparo no dia seguinte às 03:00 BRT = 06:00 UTC.
    var afterTarget = new DateTimeOffset(2026, 12, 30, 7, 0, 0, TimeSpan.Zero);
    var nextDay = DailyLiturgyAudioPrewarmWorker.ComputeNextRunUtc(afterTarget, "03:00");
    Assert.Equal(new DateTimeOffset(2026, 12, 31, 6, 0, 0, TimeSpan.Zero), nextDay);
  }

  private static (
    AudioTrackOrchestrator Orchestrator,
    InMemoryTrackRepository Repo,
    InMemoryUsageLedger Ledger,
    CountingTtsProvider Tts,
    InMemoryObjectStorage Storage) CreateOrchestrator()
  {
    var repo = new InMemoryTrackRepository();
    var ledger = new InMemoryUsageLedger();
    var tts = new CountingTtsProvider();
    var storage = new InMemoryObjectStorage();
    var orchestrator = new AudioTrackOrchestrator(
      new LiturgicalTextNormalizer(),
      repo,
      ledger,
      new CountingGenerationLock(),
      tts,
      storage,
      new FakeAudioSettings(),
      new FixedTimeProvider(FixedNow));

    return (orchestrator, repo, ledger, tts, storage);
  }

  private sealed class FakeLiturgyAudioSource(bool includeSecondReading, bool isLiveOrigin = true) : ILiturgyAudioSource
  {
    public Task<Result<LiturgyWordAudioSource>> GetLiturgyWordAsync(
      DateOnly date,
      bool forceRefresh = false,
      CancellationToken cancellationToken = default)
    {
      var second = includeSecondReading
        ? new LiturgyReadingAudioInput(LiturgyAudioSectionKind.SecondReading, "1Cor 13,1-4", "Segunda Leitura", "A caridade é paciente.")
        : null;

      return Task.FromResult(Result.Success(new LiturgyWordAudioSource(
        Date: date,
        CelebrationTitle: "Feria do Tempo do Natal",
        FirstReading: new LiturgyReadingAudioInput(LiturgyAudioSectionKind.FirstReading, "Gn 1,1-5", "Primeira Leitura", "No princípio Deus criou o céu e a terra."),
        Psalm: new LiturgyPsalmAudioInput("Sl 22(23)", "O Senhor é o pastor que me conduz.", "Pelos prados e campinas verdejantes ele me leva a descansar."),
        SecondReading: second,
        Gospel: new LiturgyReadingAudioInput(LiturgyAudioSectionKind.Gospel, "Jo 1,1-5", "Evangelho", "No princípio era a Palavra."),
        IsLiveOrigin: isLiveOrigin)));
    }
  }

  private sealed class MutableLiturgyAudioSource(bool isLiveOrigin, string gospelSuffix) : ILiturgyAudioSource
  {
    public bool IsLiveOrigin { get; set; } = isLiveOrigin;
    public string GospelSuffix { get; set; } = gospelSuffix;

    public Task<Result<LiturgyWordAudioSource>> GetLiturgyWordAsync(
      DateOnly date,
      bool forceRefresh = false,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(new LiturgyWordAudioSource(
        Date: date,
        CelebrationTitle: "Feria do Tempo do Natal",
        FirstReading: new LiturgyReadingAudioInput(LiturgyAudioSectionKind.FirstReading, "Gn 1,1-5", "Primeira Leitura", "No princípio Deus criou o céu e a terra."),
        Psalm: new LiturgyPsalmAudioInput("Sl 22(23)", "O Senhor é o pastor que me conduz.", "Pelos prados e campinas verdejantes ele me leva a descansar."),
        SecondReading: null,
        Gospel: new LiturgyReadingAudioInput(LiturgyAudioSectionKind.Gospel, "Jo 1,1-5", "Evangelho", $"No princípio era a Palavra. {GospelSuffix}"),
        IsLiveOrigin: IsLiveOrigin)));
  }

  private sealed class FakeBibleAudioSource : IBibleAudioSource
  {
    public Task<Result<BibleChapterAudioSource>> GetChapterAsync(int canonicalIndex, CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(new BibleChapterAudioSource(
        CanonicalIndex: canonicalIndex,
        BookAbbreviation: "Gn",
        BookName: "Gênesis",
        ChapterNumber: canonicalIndex,
        Verses: [$"Texto do capítulo {canonicalIndex} do Livro do Gênesis."])));

    public Task<Result<BibleDayAudioSource>> GetUserDayAsync(Guid userId, int dayNumber, CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(new BibleDayAudioSource(
        DayNumber: dayNumber,
        ScheduledDate: new DateOnly(2026, 12, 30),
        Chapters:
        [
          new BibleChapterAudioSource(1, "Gn", "Gênesis", 1, ["No princípio, Deus criou o céu e a terra."]),
          new BibleChapterAudioSource(2, "Gn", "Gênesis", 2, ["Assim foram concluídos o céu e a terra."])
        ])));

    public Task<Result<IReadOnlyList<int>>> GetStandardPlanChaptersForDaysAsync(
      int fromDay,
      int toDay,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success<IReadOnlyList<int>>([1, 2]));
  }

  private sealed class FakeDurationCalculator(int durationSeconds) : IMp3DurationCalculator
  {
    public int? EstimateDurationSeconds(ReadOnlySpan<byte> mp3Bytes) => durationSeconds;
  }
}
