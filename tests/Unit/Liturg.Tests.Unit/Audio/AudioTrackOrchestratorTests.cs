using Liturg.Modules.Audio.Application.Contracts;
using Liturg.Modules.Audio.Application.Services;
using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Audio.Domain.Contracts;
using Liturg.Modules.Audio.Domain.Entities;
using Liturg.Modules.Audio.Domain.Normalization;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Audio;

/// <summary>
/// Testes unitários do <see cref="AudioTrackOrchestrator"/> cobrindo cache-first, single-flight, guardrails de custo e falhas externas.
/// </summary>
public sealed class AudioTrackOrchestratorTests
{
  private static readonly DateTimeOffset FixedNow = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

  /// <summary>
  /// Garante que cache hit retorna Presigned URL sem adquirir lock nem chamar ElevenLabs, registrando evento com 0 caracteres.
  /// </summary>
  [Fact]
  public async Task Cache_hit_returns_presigned_url_without_calling_lock_or_tts_provider()
  {
    var normalizer = new LiturgicalTextNormalizer();
    var settings = new FakeAudioSettings();
    var repo = new InMemoryTrackRepository();
    var ledger = new InMemoryUsageLedger();
    var lockMock = new CountingGenerationLock();
    var tts = new CountingTtsProvider();
    var storage = new InMemoryObjectStorage();
    var orchestrator = new AudioTrackOrchestrator(
      normalizer,
      repo,
      ledger,
      lockMock,
      tts,
      storage,
      settings,
      new FixedTimeProvider(FixedNow));

    var normalized = normalizer.NormalizeBibleChapter("Gn", 1, ["No princípio, Deus criou o céu e a terra."]).Value;
    var hash = normalizer.ComputeContentHash(normalized.NormalizedText, settings.VoiceId, settings.ModelId, normalized.NormalizerVersion);
    var readyTrack = AudioTrack.CreateGenerating(
      AudioTrackScope.BibleChapter,
      "bible:chapter:1",
      hash,
      settings.VoiceId,
      settings.ModelId,
      normalized.NormalizerVersion,
      "bible/bible/chapter/1/cached.mp3",
      normalized.CharacterCount,
      FixedNow.AddHours(-2)).Value;
    readyTrack.MarkReady("bible/bible/chapter/1/cached.mp3", 95, 760_000, FixedNow.AddHours(-2));
    await repo.AddAsync(readyTrack);

    var userId = Guid.NewGuid();
    var result = await orchestrator.ResolveOrGenerateAsync(
      new ResolveAudioTrackRequest(
        AudioTrackScope.BibleChapter,
        "bible:chapter:1",
        "chapter-1",
        "Gênesis 1",
        normalized,
        TtsTriggerSource.OnDemand,
        userId));

    Assert.True(result.IsSuccess);
    Assert.True(result.Value.CacheHit);
    Assert.Equal(readyTrack.Id, result.Value.TrackId);
    Assert.Contains("cached.mp3", result.Value.AudioUrl);
    Assert.Equal(0, lockMock.AcquireCalls);
    Assert.Equal(0, tts.SynthesizeCalls);
    Assert.Single(ledger.Events);
    Assert.True(ledger.Events[0].CacheHit);
    Assert.Equal(0, ledger.Events[0].CharacterCount);
    Assert.Equal(0m, ledger.Events[0].EstimatedCostUsd);
  }

  /// <summary>
  /// Garante que cache miss adquire lock, sintetiza no ElevenLabs, faz upload no MinIO, persiste faixa pronta e grava ledger.
  /// </summary>
  [Fact]
  public async Task Cache_miss_synthesizes_uploads_persists_ready_track_and_records_cost()
  {
    var normalizer = new LiturgicalTextNormalizer();
    var settings = new FakeAudioSettings();
    var repo = new InMemoryTrackRepository();
    var ledger = new InMemoryUsageLedger();
    var lockMock = new CountingGenerationLock();
    var tts = new CountingTtsProvider();
    var storage = new InMemoryObjectStorage();
    var orchestrator = new AudioTrackOrchestrator(
      normalizer,
      repo,
      ledger,
      lockMock,
      tts,
      storage,
      settings,
      new FixedTimeProvider(FixedNow));

    var normalized = normalizer.NormalizeBibleChapter("Jo", 1, ["No princípio era a Palavra."]).Value;
    var userId = Guid.NewGuid();

    var first = await orchestrator.ResolveOrGenerateAsync(
      new ResolveAudioTrackRequest(
        AudioTrackScope.BibleChapter,
        "bible:chapter:1018",
        "chapter-1018",
        "São João 1",
        normalized,
        TtsTriggerSource.OnDemand,
        userId));

    Assert.True(first.IsSuccess);
    Assert.False(first.Value.CacheHit);
    Assert.Equal(1, lockMock.AcquireCalls);
    Assert.Equal(1, tts.SynthesizeCalls);
    Assert.Single(storage.UploadedKeys);
    Assert.Single(ledger.Events);
    Assert.False(ledger.Events[0].CacheHit);
    Assert.Equal(normalized.CharacterCount, ledger.Events[0].CharacterCount);
    Assert.True(ledger.Events[0].EstimatedCostUsd > 0m);

    // Segunda chamada deve ser 100% cache hit.
    var second = await orchestrator.ResolveOrGenerateAsync(
      new ResolveAudioTrackRequest(
        AudioTrackScope.BibleChapter,
        "bible:chapter:1018",
        "chapter-1018",
        "São João 1",
        normalized,
        TtsTriggerSource.OnDemand,
        userId));

    Assert.True(second.IsSuccess);
    Assert.True(second.Value.CacheHit);
    Assert.Equal(first.Value.TrackId, second.Value.TrackId);
    Assert.Equal(1, tts.SynthesizeCalls);
  }

  /// <summary>
  /// Garante que uma leitura diária da Liturgia já pronta no cache é reutilizada entre usuários mesmo se houver
  /// pequena variação textual (ContentHash distinto) para o mesmo recurso, voz, modelo e versão do normalizador.
  /// </summary>
  [Fact]
  public async Task Liturgy_section_reuses_ready_track_by_resource_and_identity_even_when_text_drifts()
  {
    var normalizer = new LiturgicalTextNormalizer();
    var settings = new FakeAudioSettings();
    var repo = new InMemoryTrackRepository();
    var ledger = new InMemoryUsageLedger();
    var lockMock = new CountingGenerationLock();
    var tts = new CountingTtsProvider();
    var storage = new InMemoryObjectStorage();
    var orchestrator = new AudioTrackOrchestrator(
      normalizer,
      repo,
      ledger,
      lockMock,
      tts,
      storage,
      settings,
      new FixedTimeProvider(FixedNow));

    var textV1 = normalizer.NormalizeLiturgyReading(
      LiturgyAudioSectionKind.Gospel,
      "Jo 1,1-5",
      "Evangelho",
      "No princípio era a Palavra.").Value;

    var textV2 = normalizer.NormalizeLiturgyReading(
      LiturgyAudioSectionKind.Gospel,
      "Jo 1,1-5",
      "Evangelho",
      "No princípio era a Palavra, e a Palavra estava com Deus.").Value;

    var first = await orchestrator.ResolveOrGenerateAsync(
      new ResolveAudioTrackRequest(
        AudioTrackScope.LiturgySection,
        "liturgy:2026-12-30:gospel",
        "Gospel",
        "Evangelho (Jo 1,1-5)",
        textV1,
        TtsTriggerSource.DailyJob,
        null));

    Assert.True(first.IsSuccess);
    Assert.False(first.Value.CacheHit);
    Assert.Equal(1, tts.SynthesizeCalls);

    var secondUser = await orchestrator.ResolveOrGenerateAsync(
      new ResolveAudioTrackRequest(
        AudioTrackScope.LiturgySection,
        "liturgy:2026-12-30:gospel",
        "Gospel",
        "Evangelho (Jo 1,1-5)",
        textV2,
        TtsTriggerSource.OnDemand,
        Guid.NewGuid()));

    Assert.True(secondUser.IsSuccess);
    Assert.True(secondUser.Value.CacheHit);
    Assert.Equal(first.Value.TrackId, secondUser.Value.TrackId);
    Assert.Equal(1, tts.SynthesizeCalls);
    Assert.Single(repo.AllTracks);
  }

  /// <summary>
  /// Garante que o cancelamento do cliente durante uma síntese já iniciada não aborta a persistência global
  /// nem provoca segunda chamada ao ElevenLabs pelo usuário seguinte.
  /// </summary>
  [Fact]
  public async Task Client_cancellation_during_synthesis_still_persists_track_for_subsequent_users()
  {
    var normalizer = new LiturgicalTextNormalizer();
    var settings = new FakeAudioSettings();
    var repo = new InMemoryTrackRepository();
    var ledger = new InMemoryUsageLedger();
    var lockMock = new CountingGenerationLock();
    using var callerCts = new CancellationTokenSource();
    var tts = new CancellingOnCallTtsProvider(() => callerCts.Cancel());
    var storage = new InMemoryObjectStorage();
    var orchestrator = new AudioTrackOrchestrator(
      normalizer,
      repo,
      ledger,
      lockMock,
      tts,
      storage,
      settings,
      new FixedTimeProvider(FixedNow));

    var normalized = normalizer.NormalizeLiturgyReading(
      LiturgyAudioSectionKind.FirstReading,
      "Gn 1,1-5",
      "Primeira Leitura",
      "No princípio Deus criou o céu e a terra.").Value;

    // A primeira requisição cancela no meio da síntese, mas o trabalho global conclui e salva Ready.
    var first = await orchestrator.ResolveOrGenerateAsync(
      new ResolveAudioTrackRequest(
        AudioTrackScope.LiturgySection,
        "liturgy:2026-12-30:first-reading",
        "FirstReading",
        "Primeira Leitura",
        normalized,
        TtsTriggerSource.OnDemand,
        Guid.NewGuid()),
      callerCts.Token);

    Assert.True(first.IsSuccess);
    Assert.Equal(1, tts.SynthesizeCalls);
    Assert.Single(repo.AllTracks);
    Assert.Equal(AudioTrackStatus.Ready, repo.AllTracks[0].Status);

    // Segundo usuário reutiliza a faixa pronta sem nova chamada ao ElevenLabs.
    var second = await orchestrator.ResolveOrGenerateAsync(
      new ResolveAudioTrackRequest(
        AudioTrackScope.LiturgySection,
        "liturgy:2026-12-30:first-reading",
        "FirstReading",
        "Primeira Leitura",
        normalized,
        TtsTriggerSource.OnDemand,
        Guid.NewGuid()));

    Assert.True(second.IsSuccess);
    Assert.True(second.Value.CacheHit);
    Assert.Equal(1, tts.SynthesizeCalls);
  }

  private sealed class CancellingOnCallTtsProvider(Action onSynthesize) : ITextToSpeechProvider
  {
    public int SynthesizeCalls { get; private set; }
    public string ProviderName => "ElevenLabs";

    public Task<Result<TtsSynthesisResult>> SynthesizeAsync(
      TtsSynthesisRequest request,
      CancellationToken cancellationToken = default)
    {
      SynthesizeCalls++;
      onSynthesize();
      Assert.False(cancellationToken.IsCancellationRequested);

      byte[] bytes = [0xFF, 0xFB, 0x50, 0x00, 0x01, 0x02];
      return Task.FromResult(Result.Success(new TtsSynthesisResult(
        bytes,
        "audio/mpeg",
        10,
        bytes.LongLength,
        request.NormalizedText.Length,
        ProviderName,
        request.VoiceId ?? "voice-liturg-main",
        request.ModelId ?? AudioModule.DefaultModelId)));
    }
  }

  /// <summary>
  /// Garante que o guardrail de cota diária por usuário bloqueia novas gerações (429) mantendo cache hits liberados.
  /// </summary>
  [Fact]
  public async Task Exceeding_user_daily_quota_blocks_cache_miss_with_rate_limit_error()
  {
    var normalizer = new LiturgicalTextNormalizer();
    var settings = new FakeAudioSettings { MaxOnDemandGenerationsPerUserPerDay = 1 };
    var repo = new InMemoryTrackRepository();
    var ledger = new InMemoryUsageLedger();
    var lockMock = new CountingGenerationLock();
    var tts = new CountingTtsProvider();
    var storage = new InMemoryObjectStorage();
    var orchestrator = new AudioTrackOrchestrator(
      normalizer,
      repo,
      ledger,
      lockMock,
      tts,
      storage,
      settings,
      new FixedTimeProvider(FixedNow));

    var userId = Guid.NewGuid();
    var ch1 = normalizer.NormalizeBibleChapter("Gn", 1, ["No princípio Deus criou o céu e a terra."]).Value;
    var ch2 = normalizer.NormalizeBibleChapter("Gn", 2, ["Assim foram concluídos o céu e a terra."]).Value;

    var ok = await orchestrator.ResolveOrGenerateAsync(
      new ResolveAudioTrackRequest(AudioTrackScope.BibleChapter, "bible:chapter:1", "chapter-1", "Gênesis 1", ch1, TtsTriggerSource.OnDemand, userId));
    Assert.True(ok.IsSuccess);

    var blocked = await orchestrator.ResolveOrGenerateAsync(
      new ResolveAudioTrackRequest(AudioTrackScope.BibleChapter, "bible:chapter:2", "chapter-2", "Gênesis 2", ch2, TtsTriggerSource.OnDemand, userId));

    Assert.True(blocked.IsFailure);
    Assert.Equal(AudioErrors.UserDailyQuotaExceeded.Code, blocked.Error.Code);
    Assert.Equal(ErrorType.RateLimit, blocked.Error.ErrorType);
    Assert.Equal(1, tts.SynthesizeCalls);

    // Capítulo 1 já cacheado continua liberado mesmo após atingir a cota diária.
    var stillCached = await orchestrator.ResolveOrGenerateAsync(
      new ResolveAudioTrackRequest(AudioTrackScope.BibleChapter, "bible:chapter:1", "chapter-1", "Gênesis 1", ch1, TtsTriggerSource.OnDemand, userId));
    Assert.True(stillCached.IsSuccess);
    Assert.True(stillCached.Value.CacheHit);
  }

  /// <summary>
  /// Garante que o circuit breaker mensal bloqueia cache miss quando o orçamento global de caracteres seria excedido.
  /// </summary>
  [Fact]
  public async Task Exceeding_monthly_character_budget_triggers_circuit_breaker_without_calling_tts()
  {
    var normalizer = new LiturgicalTextNormalizer();
    var settings = new FakeAudioSettings { MonthlyCharacterBudget = 20 };
    var repo = new InMemoryTrackRepository();
    var ledger = new InMemoryUsageLedger();
    var lockMock = new CountingGenerationLock();
    var tts = new CountingTtsProvider();
    var storage = new InMemoryObjectStorage();
    var orchestrator = new AudioTrackOrchestrator(
      normalizer,
      repo,
      ledger,
      lockMock,
      tts,
      storage,
      settings,
      new FixedTimeProvider(FixedNow));

    var ch1 = normalizer.NormalizeBibleChapter("Gn", 1, ["No princípio, Deus criou o céu e a terra."]).Value;
    var blocked = await orchestrator.ResolveOrGenerateAsync(
      new ResolveAudioTrackRequest(AudioTrackScope.BibleChapter, "bible:chapter:1", "chapter-1", "Gênesis 1", ch1, TtsTriggerSource.OnDemand, Guid.NewGuid()));

    Assert.True(blocked.IsFailure);
    Assert.Equal(AudioErrors.MonthlyBudgetExceeded.Code, blocked.Error.Code);
    Assert.Equal(0, tts.SynthesizeCalls);
  }

  /// <summary>
  /// Garante que falha no provedor TTS marca a faixa como Failed e retorna Result.Failure.
  /// </summary>
  [Fact]
  public async Task Tts_provider_failure_marks_track_failed_and_propagates_error()
  {
    var normalizer = new LiturgicalTextNormalizer();
    var settings = new FakeAudioSettings();
    var repo = new InMemoryTrackRepository();
    var ledger = new InMemoryUsageLedger();
    var lockMock = new CountingGenerationLock();
    var tts = new CountingTtsProvider { NextFailure = AudioErrors.ProviderFailure("HTTP 503") };
    var storage = new InMemoryObjectStorage();
    var orchestrator = new AudioTrackOrchestrator(
      normalizer,
      repo,
      ledger,
      lockMock,
      tts,
      storage,
      settings,
      new FixedTimeProvider(FixedNow));

    var ch1 = normalizer.NormalizeBibleChapter("Gn", 1, ["No princípio, Deus criou o céu e a terra."]).Value;
    var result = await orchestrator.ResolveOrGenerateAsync(
      new ResolveAudioTrackRequest(AudioTrackScope.BibleChapter, "bible:chapter:1", "chapter-1", "Gênesis 1", ch1, TtsTriggerSource.OnDemand, Guid.NewGuid()));

    Assert.True(result.IsFailure);
    Assert.Equal("audio.tts_provider_failure", result.Error.Code);
    var saved = Assert.Single(repo.AllTracks);
    Assert.Equal(AudioTrackStatus.Failed, saved.Status);
  }

  internal sealed class FakeAudioSettings : IAudioSynthesisSettings
  {
    public string VoiceId { get; set; } = "voice-liturg-test";
    public string ModelId { get; set; } = AudioModule.DefaultModelId;
    public string OutputFormat { get; set; } = AudioModule.DefaultOutputFormat;
    public TimeSpan PresignedUrlTtl { get; set; } = TimeSpan.FromMinutes(15);
    public int MaxOnDemandGenerationsPerUserPerDay { get; set; } = 15;
    public long MonthlyCharacterBudget { get; set; } = 500_000;
    public decimal EstimatedUsdPer1000Characters { get; set; } = 0.22m;
  }

  internal sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
  {
    public override DateTimeOffset GetUtcNow() => utcNow;
  }

  internal sealed class InMemoryTrackRepository : IAudioTrackRepository
  {
    private readonly object _sync = new();
    private readonly List<AudioTrack> _tracks = [];
    public IReadOnlyList<AudioTrack> AllTracks
    {
      get
      {
        lock (_sync)
        {
          return _tracks.ToArray();
        }
      }
    }

    public Task<AudioTrack?> GetByCacheKeyAsync(AudioCacheKey cacheKey, CancellationToken cancellationToken = default)
    {
      lock (_sync)
      {
        return Task.FromResult(_tracks.FirstOrDefault(t => t.CacheKey == cacheKey));
      }
    }

    public Task<AudioTrack?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
      lock (_sync)
      {
        return Task.FromResult(_tracks.FirstOrDefault(t => t.Id == id));
      }
    }

    public Task<AudioTrack?> GetLatestReadyByResourceKeyAsync(string resourceKey, CancellationToken cancellationToken = default)
    {
      lock (_sync)
      {
        return Task.FromResult(
          _tracks
            .Where(t => t.ResourceKey == resourceKey && t.Status == AudioTrackStatus.Ready)
            .OrderByDescending(t => t.CreatedAtUtc)
            .FirstOrDefault());
      }
    }

    public Task<AudioTrack?> GetReadyByResourceAndIdentityAsync(
      string resourceKey,
      string voiceId,
      string modelId,
      string normalizerVersion,
      CancellationToken cancellationToken = default)
    {
      lock (_sync)
      {
        return Task.FromResult(
          _tracks
            .Where(t => t.ResourceKey == resourceKey
              && t.VoiceId == voiceId
              && t.ModelId == modelId
              && t.NormalizerVersion == normalizerVersion
              && t.Status == AudioTrackStatus.Ready)
            .OrderByDescending(t => t.CreatedAtUtc)
            .FirstOrDefault());
      }
    }

    public Task DeleteAsync(Guid trackId, CancellationToken cancellationToken = default)
    {
      lock (_sync)
      {
        _tracks.RemoveAll(t => t.Id == trackId);
      }

      return Task.CompletedTask;
    }

    public Task AddAsync(AudioTrack track, CancellationToken cancellationToken = default)
    {
      lock (_sync)
      {
        _tracks.Add(track);
      }

      return Task.CompletedTask;
    }

    public Task UpdateAsync(AudioTrack track, CancellationToken cancellationToken = default) =>
      Task.CompletedTask;

    public Task TouchLastAccessedAsync(Guid trackId, DateTimeOffset accessedAtUtc, CancellationToken cancellationToken = default)
    {
      lock (_sync)
      {
        _tracks.FirstOrDefault(t => t.Id == trackId)?.TouchAccess(accessedAtUtc);
      }

      return Task.CompletedTask;
    }

    public Task<AudioTrackCacheSummary> GetCacheSummaryAsync(
      string todayLiturgyPrefix,
      CancellationToken cancellationToken = default)
    {
      var ready = _tracks.Where(t => t.Status == AudioTrackStatus.Ready).ToList();
      var prefix = string.IsNullOrWhiteSpace(todayLiturgyPrefix) ? string.Empty : todayLiturgyPrefix.Trim();
      var todaySections = prefix.Length == 0
        ? Array.Empty<string>()
        : ready
            .Where(t => t.Scope == AudioTrackScope.LiturgySection && t.ResourceKey.StartsWith(prefix, StringComparison.Ordinal))
            .Select(t => t.ResourceKey[prefix.Length..])
            .Distinct(StringComparer.Ordinal)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToArray();

      return Task.FromResult(new AudioTrackCacheSummary(
        LiturgyReadyCount: ready.Count(t => t.Scope == AudioTrackScope.LiturgySection),
        BibleReadyCount: ready.Count(t => t.Scope == AudioTrackScope.BibleChapter),
        FreeSampleReadyCount: ready.Count(t => t.Scope == AudioTrackScope.FreeSample),
        FailedCount: _tracks.Count(t => t.Status == AudioTrackStatus.Failed),
        TotalFileSizeBytes: ready.Sum(t => t.FileSizeBytes),
        TodayLiturgySections: Array.AsReadOnly(todaySections)));
    }

    public Task<IReadOnlyList<AudioTrackSummaryItem>> ListRecentAsync(
      int limit,
      CancellationToken cancellationToken = default)
    {
      var items = _tracks
        .OrderByDescending(t => t.Status == AudioTrackStatus.Failed)
        .ThenByDescending(t => t.LastAccessedAtUtc)
        .Take(Math.Clamp(limit, 1, 100))
        .Select(t => new AudioTrackSummaryItem(
          t.Id,
          t.Scope,
          t.ResourceKey,
          t.Status,
          t.CharacterCount,
          t.FileSizeBytes,
          t.DurationSeconds,
          t.ErrorMessage,
          t.CreatedAtUtc,
          t.LastAccessedAtUtc))
        .ToArray();

      return Task.FromResult<IReadOnlyList<AudioTrackSummaryItem>>(Array.AsReadOnly(items));
    }
  }

  internal sealed class InMemoryUsageLedger : ITtsUsageLedgerRepository
  {
    private readonly object _sync = new();
    public List<TtsUsageEvent> Events { get; } = [];

    public Task RecordAsync(TtsUsageEvent usageEvent, CancellationToken cancellationToken = default)
    {
      lock (_sync)
      {
        Events.Add(usageEvent);
      }

      return Task.CompletedTask;
    }

    public Task<int> CountUserOnDemandGenerationsAsync(
      Guid userId,
      DateTimeOffset sinceUtc,
      CancellationToken cancellationToken = default)
    {
      lock (_sync)
      {
        return Task.FromResult(Events.Count(e =>
          e.UserId == userId
          && !e.CacheHit
          && e.TriggerSource == TtsTriggerSource.OnDemand
          && e.CreatedAtUtc >= sinceUtc));
      }
    }

    public Task<long> SumSynthesizedCharactersAsync(
      DateTimeOffset fromUtc,
      DateTimeOffset toUtcExclusive,
      CancellationToken cancellationToken = default)
    {
      lock (_sync)
      {
        return Task.FromResult(Events
          .Where(e => !e.CacheHit && e.CreatedAtUtc >= fromUtc && e.CreatedAtUtc < toUtcExclusive)
          .Sum(e => (long)e.CharacterCount));
      }
    }

    public Task<TtsUsagePeriodSummary> GetPeriodSummaryAsync(
      DateTimeOffset fromUtc,
      DateTimeOffset toUtcExclusive,
      CancellationToken cancellationToken = default)
    {
      var inWindow = Events.Where(e => e.CreatedAtUtc >= fromUtc && e.CreatedAtUtc < toUtcExclusive).ToList();
      var hits = inWindow.LongCount(e => e.CacheHit);
      var misses = inWindow.LongCount(e => !e.CacheHit);
      var chars = inWindow.Where(e => !e.CacheHit).Sum(e => (long)e.CharacterCount);
      var cost = inWindow.Where(e => !e.CacheHit).Sum(e => e.EstimatedCostUsd);
      var lastDaily = Events
        .Where(e => e.TriggerSource == TtsTriggerSource.DailyJob)
        .OrderByDescending(e => e.CreatedAtUtc)
        .Select(e => (DateTimeOffset?)e.CreatedAtUtc)
        .FirstOrDefault();

      return Task.FromResult(new TtsUsagePeriodSummary(
        TotalRequests: hits + misses,
        CacheHits: hits,
        CacheMisses: misses,
        SynthesizedCharacters: chars,
        EstimatedCostUsd: cost,
        LastDailyPrewarmAtUtc: lastDaily));
    }
  }

  internal sealed class CountingGenerationLock : IAudioGenerationLock
  {
    private int _acquireCalls;
    public int AcquireCalls => Volatile.Read(ref _acquireCalls);

    public Task<Result<IAsyncDisposable>> TryAcquireAsync(
      string lockKey,
      TimeSpan timeout,
      CancellationToken cancellationToken = default)
    {
      Interlocked.Increment(ref _acquireCalls);
      return Task.FromResult(Result.Success<IAsyncDisposable>(new NoOpDisposable()));
    }

    private sealed class NoOpDisposable : IAsyncDisposable
    {
      public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
  }

  internal sealed class CountingTtsProvider : ITextToSpeechProvider
  {
    private int _synthesizeCalls;
    public string ProviderName => "ElevenLabs";
    public int SynthesizeCalls => Volatile.Read(ref _synthesizeCalls);
    public Error? NextFailure { get; set; }

    public Task<Result<TtsSynthesisResult>> SynthesizeAsync(
      TtsSynthesisRequest request,
      CancellationToken cancellationToken = default)
    {
      Interlocked.Increment(ref _synthesizeCalls);
      if (NextFailure.HasValue)
      {
        return Task.FromResult(Result.Failure<TtsSynthesisResult>(NextFailure.Value));
      }

      var bytes = new byte[] { 0xFF, 0xFB, 0x50, 0x00, 0x01, 0x02, 0x03, 0x04 };
      return Task.FromResult(Result.Success(new TtsSynthesisResult(
        AudioBytes: bytes,
        MimeType: AudioTrack.DefaultMimeType,
        DurationSeconds: 18,
        FileSizeBytes: bytes.LongLength,
        CharacterCount: request.NormalizedText.Length,
        ProviderName: ProviderName,
        VoiceId: request.VoiceId ?? "voice-liturg-test",
        ModelId: request.ModelId ?? AudioModule.DefaultModelId)));
    }
  }

  internal sealed class InMemoryObjectStorage : IAudioObjectStorage
  {
    private readonly object _sync = new();
    public List<string> UploadedKeys { get; } = [];

    public Task<Result> UploadAsync(
      string objectKey,
      Stream content,
      string contentType,
      CancellationToken cancellationToken = default)
    {
      lock (_sync)
      {
        UploadedKeys.Add(objectKey);
      }

      return Task.FromResult(Result.Success());
    }

    public Task<Result<bool>> ExistsAsync(string objectKey, CancellationToken cancellationToken = default)
    {
      lock (_sync)
      {
        return Task.FromResult(Result.Success(UploadedKeys.Contains(objectKey)));
      }
    }

    public Task<Result> DeleteAsync(string objectKey, CancellationToken cancellationToken = default)
    {
      lock (_sync)
      {
        UploadedKeys.Remove(objectKey);
      }

      return Task.FromResult(Result.Success());
    }

    public Task<Result<PresignedAudioUrl>> GetPresignedReadUrlAsync(
      string objectKey,
      TimeSpan? ttl = null,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(new PresignedAudioUrl(
        $"https://media.liturg.test/liturg-audio/{objectKey}?X-Amz-Signature=fake",
        FixedNow.Add(ttl ?? TimeSpan.FromMinutes(15)))));
  }
}
