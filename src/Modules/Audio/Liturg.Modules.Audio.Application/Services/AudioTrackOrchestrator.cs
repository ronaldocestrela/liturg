using Liturg.Modules.Audio.Application.Contracts;
using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Audio.Domain.Contracts;
using Liturg.Modules.Audio.Domain.Entities;
using Liturg.Modules.Audio.Domain.Normalization;
using Liturg.SharedKernel;

namespace Liturg.Modules.Audio.Application.Services;

/// <summary>
/// Solicitação interna de resolução (cache-first + single-flight) de uma faixa individual de áudio.
/// </summary>
/// <param name="Scope">Escopo funcional da faixa.</param>
/// <param name="ResourceKey">Chave canônica do recurso (ex.: <c>liturgy:2026-12-30:gospel</c> ou <c>bible:chapter:1</c>).</param>
/// <param name="SectionKey">Chave curta da seção/capítulo para o player.</param>
/// <param name="Title">Título amigável da faixa.</param>
/// <param name="Normalized">Texto normalizado pronto para síntese.</param>
/// <param name="TriggerSource">Origem operacional da requisição.</param>
/// <param name="UserId">Identificador do usuário assinante, ou <c>null</c> para jobs/CLI.</param>
public sealed record ResolveAudioTrackRequest(
  AudioTrackScope Scope,
  string ResourceKey,
  string SectionKey,
  string Title,
  NormalizedNarrationText Normalized,
  TtsTriggerSource TriggerSource,
  Guid? UserId);

/// <summary>
/// Orquestrador central de cache global determinístico, lock distribuído single-flight, guardrails de custo
/// e emissão de Presigned URLs do módulo <c>Audio</c> (ADR-0055 e ADR-0056).
/// </summary>
/// <param name="normalizer">Normalizador litúrgico e calculador de hash determinístico.</param>
/// <param name="trackRepository">Repositório de metadados de faixas.</param>
/// <param name="usageLedger">Repositório append-only do ledger de uso/custo TTS.</param>
/// <param name="generationLock">Lock distribuído single-flight (SQL Server <c>sp_getapplock</c>).</param>
/// <param name="ttsProvider">Provedor TTS (ElevenLabs).</param>
/// <param name="objectStorage">Armazenamento de objetos S3/MinIO.</param>
/// <param name="settings">Configurações somente leitura de voz, modelo, TTL e guardrails.</param>
/// <param name="timeProvider">Provedor de relógio UTC.</param>
public sealed class AudioTrackOrchestrator(
  LiturgicalTextNormalizer normalizer,
  IAudioTrackRepository trackRepository,
  ITtsUsageLedgerRepository usageLedger,
  IAudioGenerationLock generationLock,
  ITextToSpeechProvider ttsProvider,
  IAudioObjectStorage objectStorage,
  IAudioSynthesisSettings settings,
  TimeProvider timeProvider)
{
  private static readonly TimeSpan GenerationLockTimeout = TimeSpan.FromSeconds(45);

  /// <summary>
  /// Verifica se uma faixa já se encontra pronta no cache global sem disparar síntese nem gravar eventos.
  /// </summary>
  /// <param name="resourceKey">Chave canônica do recurso.</param>
  /// <param name="normalized">Texto normalizado.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><c>true</c> quando a faixa está persistida em estado <see cref="AudioTrackStatus.Ready"/>.</returns>
  public async Task<bool> IsCachedReadyAsync(
    string resourceKey,
    NormalizedNarrationText normalized,
    CancellationToken cancellationToken = default)
  {
    var cacheKey = BuildCacheKey(resourceKey, normalized);
    var existing = await trackRepository.GetByCacheKeyAsync(cacheKey, cancellationToken);
    return existing is not null && existing.Status == AudioTrackStatus.Ready;
  }

  /// <summary>
  /// Calcula o custo estimado em USD para uma quantidade de caracteres segundo a taxa configurada.
  /// </summary>
  /// <param name="characterCount">Quantidade de caracteres.</param>
  /// <returns>Custo estimado arredondado em 6 casas decimais.</returns>
  public decimal EstimateCostUsd(long characterCount)
  {
    if (characterCount <= 0 || settings.EstimatedUsdPer1000Characters <= 0m)
    {
      return 0m;
    }

    return decimal.Round(
      (characterCount / 1000m) * settings.EstimatedUsdPer1000Characters,
      6,
      MidpointRounding.AwayFromZero);
  }

  /// <summary>
  /// Resolve uma faixa de áudio em modo cache-first; em cache miss, aplica lock single-flight e guardrails de custo antes da síntese.
  /// </summary>
  /// <param name="request">Dados da faixa solicitada.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com metadados e Presigned URL pronta para reprodução, ou erro tipado.</returns>
  public async Task<Result<AudioTrackPlaybackDto>> ResolveOrGenerateAsync(
    ResolveAudioTrackRequest request,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(request);

    var cacheKey = BuildCacheKey(request.ResourceKey, request.Normalized);

    // Fast path sem lock: se já está pronta no catálogo, registra cache hit e emite Presigned URL.
    var existing = await trackRepository.GetByCacheKeyAsync(cacheKey, cancellationToken);
    if (existing is not null && existing.Status == AudioTrackStatus.Ready)
    {
      return await CompleteCacheHitAsync(existing, request, cancellationToken);
    }

    // Slow path protegido por lock single-flight (impede thundering herd para o mesmo conteúdo).
    var lockKey = $"audio:gen:{cacheKey.ContentHash}";
    var lockResult = await generationLock.TryAcquireAsync(lockKey, GenerationLockTimeout, cancellationToken);
    if (lockResult.IsFailure)
    {
      return Result.Failure<AudioTrackPlaybackDto>(lockResult.Error);
    }

    await using (lockResult.Value)
    {
      // Double-check após adquirir o lock: outra requisição pode ter concluído a faixa enquanto aguardávamos.
      var afterLock = await trackRepository.GetByCacheKeyAsync(cacheKey, cancellationToken);
      if (afterLock is not null && afterLock.Status == AudioTrackStatus.Ready)
      {
        return await CompleteCacheHitAsync(afterLock, request, cancellationToken);
      }

      // Guardrails de custo são avaliados exclusivamente em cache miss real antes de chamar o ElevenLabs.
      var guardrailResult = await CheckGuardrailsAsync(request, cancellationToken);
      if (guardrailResult.IsFailure)
      {
        return Result.Failure<AudioTrackPlaybackDto>(guardrailResult.Error);
      }

      var nowUtc = timeProvider.GetUtcNow();
      var objectKey = BuildObjectKey(request.Scope, request.ResourceKey, cacheKey.ContentHash);

      AudioTrack track;
      if (afterLock is null)
      {
        var createResult = AudioTrack.CreateGenerating(
          scope: request.Scope,
          resourceKey: cacheKey.ResourceKey,
          contentHash: cacheKey.ContentHash,
          voiceId: cacheKey.VoiceId,
          modelId: cacheKey.ModelId,
          normalizerVersion: cacheKey.NormalizerVersion,
          objectKey: objectKey,
          characterCount: request.Normalized.CharacterCount,
          nowUtc: nowUtc);

        if (createResult.IsFailure)
        {
          return Result.Failure<AudioTrackPlaybackDto>(createResult.Error);
        }

        track = createResult.Value;
        await trackRepository.AddAsync(track, cancellationToken);
      }
      else
      {
        track = afterLock;
        track.MarkGenerating(nowUtc);
        await trackRepository.UpdateAsync(track, cancellationToken);
      }

      var synthesisResult = await ttsProvider.SynthesizeAsync(
        new TtsSynthesisRequest(
          NormalizedText: request.Normalized.NormalizedText,
          VoiceId: cacheKey.VoiceId,
          ModelId: cacheKey.ModelId,
          OutputFormat: settings.OutputFormat),
        cancellationToken);

      if (synthesisResult.IsFailure)
      {
        track.MarkFailed(synthesisResult.Error.Message, timeProvider.GetUtcNow());
        await trackRepository.UpdateAsync(track, cancellationToken);
        return Result.Failure<AudioTrackPlaybackDto>(synthesisResult.Error);
      }

      var synthesis = synthesisResult.Value;

      await using (var uploadStream = new MemoryStream(synthesis.AudioBytes, writable: false))
      {
        var uploadResult = await objectStorage.UploadAsync(
          objectKey,
          uploadStream,
          synthesis.MimeType,
          cancellationToken);

        if (uploadResult.IsFailure)
        {
          track.MarkFailed(uploadResult.Error.Message, timeProvider.GetUtcNow());
          await trackRepository.UpdateAsync(track, cancellationToken);
          return Result.Failure<AudioTrackPlaybackDto>(uploadResult.Error);
        }
      }

      var completedAtUtc = timeProvider.GetUtcNow();
      var readyResult = track.MarkReady(
        objectKey: objectKey,
        durationSeconds: synthesis.DurationSeconds,
        fileSizeBytes: synthesis.FileSizeBytes,
        nowUtc: completedAtUtc);

      if (readyResult.IsFailure)
      {
        return Result.Failure<AudioTrackPlaybackDto>(readyResult.Error);
      }

      await trackRepository.UpdateAsync(track, cancellationToken);

      var estimatedCost = EstimateCostUsd(synthesis.CharacterCount);
      var usageEventResult = TtsUsageEvent.Create(
        userId: request.UserId,
        triggerSource: request.TriggerSource,
        resourceKey: track.ResourceKey,
        provider: synthesis.ProviderName,
        modelId: synthesis.ModelId,
        voiceId: synthesis.VoiceId,
        characterCount: synthesis.CharacterCount,
        estimatedCostUsd: estimatedCost,
        cacheHit: false,
        createdAtUtc: completedAtUtc);

      if (usageEventResult.IsSuccess)
      {
        await usageLedger.RecordAsync(usageEventResult.Value, cancellationToken);
      }

      var presignedResult = await objectStorage.GetPresignedReadUrlAsync(
        track.ObjectKey,
        settings.PresignedUrlTtl,
        cancellationToken);

      if (presignedResult.IsFailure)
      {
        return Result.Failure<AudioTrackPlaybackDto>(presignedResult.Error);
      }

      return Result.Success(
        new AudioTrackPlaybackDto(
          TrackId: track.Id,
          ResourceKey: track.ResourceKey,
          SectionKey: request.SectionKey,
          Title: request.Title,
          AudioUrl: presignedResult.Value.Url,
          ExpiresAtUtc: presignedResult.Value.ExpiresAtUtc,
          DurationSeconds: track.DurationSeconds,
          FileSizeBytes: track.FileSizeBytes,
          MimeType: track.MimeType,
          CacheHit: false));
    }
  }

  /// <summary>
  /// Invalida eventual áudio em cache e força nova síntese no provedor TTS e upload no MinIO sob lock single-flight,
  /// respeitando o teto mensal global de caracteres (operação administrativa do Backoffice).
  /// </summary>
  /// <param name="request">Dados da faixa a re-gerar (recomendado <see cref="TtsTriggerSource.BackofficeRegenerate"/>).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com a nova faixa pronta e Presigned URL, ou erro tipado.</returns>
  public async Task<Result<AudioTrackPlaybackDto>> RegenerateAsync(
    ResolveAudioTrackRequest request,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(request);

    var cacheKey = BuildCacheKey(request.ResourceKey, request.Normalized);
    var lockKey = $"audio:gen:{cacheKey.ContentHash}";
    var lockResult = await generationLock.TryAcquireAsync(lockKey, GenerationLockTimeout, cancellationToken);
    if (lockResult.IsFailure)
    {
      return Result.Failure<AudioTrackPlaybackDto>(lockResult.Error);
    }

    await using (lockResult.Value)
    {
      var guardrailResult = await CheckGuardrailsAsync(request, cancellationToken);
      if (guardrailResult.IsFailure)
      {
        return Result.Failure<AudioTrackPlaybackDto>(guardrailResult.Error);
      }

      var nowUtc = timeProvider.GetUtcNow();
      var objectKey = BuildObjectKey(request.Scope, request.ResourceKey, cacheKey.ContentHash);

      var existing = await trackRepository.GetByCacheKeyAsync(cacheKey, cancellationToken);
      AudioTrack track;

      if (existing is null)
      {
        var createResult = AudioTrack.CreateGenerating(
          scope: request.Scope,
          resourceKey: cacheKey.ResourceKey,
          contentHash: cacheKey.ContentHash,
          voiceId: cacheKey.VoiceId,
          modelId: cacheKey.ModelId,
          normalizerVersion: cacheKey.NormalizerVersion,
          objectKey: objectKey,
          characterCount: request.Normalized.CharacterCount,
          nowUtc: nowUtc);

        if (createResult.IsFailure)
        {
          return Result.Failure<AudioTrackPlaybackDto>(createResult.Error);
        }

        track = createResult.Value;
        await trackRepository.AddAsync(track, cancellationToken);
      }
      else
      {
        if (!string.IsNullOrWhiteSpace(existing.ObjectKey))
        {
          // Best-effort: remove o objeto anterior antes de sobrescrever; ausência no bucket não impede re-geração.
          await objectStorage.DeleteAsync(existing.ObjectKey, cancellationToken);
        }

        track = existing;
        track.MarkGenerating(nowUtc);
        await trackRepository.UpdateAsync(track, cancellationToken);
      }

      var synthesisResult = await ttsProvider.SynthesizeAsync(
        new TtsSynthesisRequest(
          NormalizedText: request.Normalized.NormalizedText,
          VoiceId: cacheKey.VoiceId,
          ModelId: cacheKey.ModelId,
          OutputFormat: settings.OutputFormat),
        cancellationToken);

      if (synthesisResult.IsFailure)
      {
        track.MarkFailed(synthesisResult.Error.Message, timeProvider.GetUtcNow());
        await trackRepository.UpdateAsync(track, cancellationToken);
        return Result.Failure<AudioTrackPlaybackDto>(synthesisResult.Error);
      }

      var synthesis = synthesisResult.Value;

      await using (var uploadStream = new MemoryStream(synthesis.AudioBytes, writable: false))
      {
        var uploadResult = await objectStorage.UploadAsync(
          objectKey,
          uploadStream,
          synthesis.MimeType,
          cancellationToken);

        if (uploadResult.IsFailure)
        {
          track.MarkFailed(uploadResult.Error.Message, timeProvider.GetUtcNow());
          await trackRepository.UpdateAsync(track, cancellationToken);
          return Result.Failure<AudioTrackPlaybackDto>(uploadResult.Error);
        }
      }

      var completedAtUtc = timeProvider.GetUtcNow();
      var readyResult = track.MarkReady(
        objectKey: objectKey,
        durationSeconds: synthesis.DurationSeconds,
        fileSizeBytes: synthesis.FileSizeBytes,
        nowUtc: completedAtUtc);

      if (readyResult.IsFailure)
      {
        return Result.Failure<AudioTrackPlaybackDto>(readyResult.Error);
      }

      await trackRepository.UpdateAsync(track, cancellationToken);

      var estimatedCost = EstimateCostUsd(synthesis.CharacterCount);
      var usageEventResult = TtsUsageEvent.Create(
        userId: request.UserId,
        triggerSource: request.TriggerSource,
        resourceKey: track.ResourceKey,
        provider: synthesis.ProviderName,
        modelId: synthesis.ModelId,
        voiceId: synthesis.VoiceId,
        characterCount: synthesis.CharacterCount,
        estimatedCostUsd: estimatedCost,
        cacheHit: false,
        createdAtUtc: completedAtUtc);

      if (usageEventResult.IsSuccess)
      {
        await usageLedger.RecordAsync(usageEventResult.Value, cancellationToken);
      }

      var presignedResult = await objectStorage.GetPresignedReadUrlAsync(
        track.ObjectKey,
        settings.PresignedUrlTtl,
        cancellationToken);

      if (presignedResult.IsFailure)
      {
        return Result.Failure<AudioTrackPlaybackDto>(presignedResult.Error);
      }

      return Result.Success(
        new AudioTrackPlaybackDto(
          TrackId: track.Id,
          ResourceKey: track.ResourceKey,
          SectionKey: request.SectionKey,
          Title: request.Title,
          AudioUrl: presignedResult.Value.Url,
          ExpiresAtUtc: presignedResult.Value.ExpiresAtUtc,
          DurationSeconds: track.DurationSeconds,
          FileSizeBytes: track.FileSizeBytes,
          MimeType: track.MimeType,
          CacheHit: false));
    }
  }

  private async Task<Result<AudioTrackPlaybackDto>> CompleteCacheHitAsync(
    AudioTrack track,
    ResolveAudioTrackRequest request,
    CancellationToken cancellationToken)
  {
    var presignedResult = await objectStorage.GetPresignedReadUrlAsync(
      track.ObjectKey,
      settings.PresignedUrlTtl,
      cancellationToken);

    if (presignedResult.IsFailure)
    {
      return Result.Failure<AudioTrackPlaybackDto>(presignedResult.Error);
    }

    var nowUtc = timeProvider.GetUtcNow();
    await trackRepository.TouchLastAccessedAsync(track.Id, nowUtc, cancellationToken);

    var usageEventResult = TtsUsageEvent.Create(
      userId: request.UserId,
      triggerSource: request.TriggerSource,
      resourceKey: track.ResourceKey,
      provider: ttsProvider.ProviderName,
      modelId: track.ModelId,
      voiceId: track.VoiceId,
      characterCount: 0,
      estimatedCostUsd: 0m,
      cacheHit: true,
      createdAtUtc: nowUtc);

    if (usageEventResult.IsSuccess)
    {
      await usageLedger.RecordAsync(usageEventResult.Value, cancellationToken);
    }

    return Result.Success(
      new AudioTrackPlaybackDto(
        TrackId: track.Id,
        ResourceKey: track.ResourceKey,
        SectionKey: request.SectionKey,
        Title: request.Title,
        AudioUrl: presignedResult.Value.Url,
        ExpiresAtUtc: presignedResult.Value.ExpiresAtUtc,
        DurationSeconds: track.DurationSeconds,
        FileSizeBytes: track.FileSizeBytes,
        MimeType: track.MimeType,
        CacheHit: true));
  }

  private async Task<Result> CheckGuardrailsAsync(
    ResolveAudioTrackRequest request,
    CancellationToken cancellationToken)
  {
    var nowUtc = timeProvider.GetUtcNow();

    if (request.TriggerSource == TtsTriggerSource.OnDemand && request.UserId.HasValue)
    {
      var startOfDayUtc = new DateTimeOffset(nowUtc.Year, nowUtc.Month, nowUtc.Day, 0, 0, 0, TimeSpan.Zero);
      var usedToday = await usageLedger.CountUserOnDemandGenerationsAsync(
        request.UserId.Value,
        startOfDayUtc,
        cancellationToken);

      if (usedToday >= settings.MaxOnDemandGenerationsPerUserPerDay)
      {
        return Result.Failure(AudioErrors.UserDailyQuotaExceeded);
      }
    }

    var startOfMonthUtc = new DateTimeOffset(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, TimeSpan.Zero);
    var startOfNextMonthUtc = startOfMonthUtc.AddMonths(1);
    var monthlyChars = await usageLedger.SumSynthesizedCharactersAsync(
      startOfMonthUtc,
      startOfNextMonthUtc,
      cancellationToken);

    if (monthlyChars + request.Normalized.CharacterCount > settings.MonthlyCharacterBudget)
    {
      return Result.Failure(AudioErrors.MonthlyBudgetExceeded);
    }

    return Result.Success();
  }

  private AudioCacheKey BuildCacheKey(string resourceKey, NormalizedNarrationText normalized)
  {
    var voiceId = string.IsNullOrWhiteSpace(settings.VoiceId) ? "default" : settings.VoiceId.Trim();
    var modelId = string.IsNullOrWhiteSpace(settings.ModelId) ? AudioModule.DefaultModelId : settings.ModelId.Trim();
    var contentHash = normalizer.ComputeContentHash(
      normalized.NormalizedText,
      voiceId,
      modelId,
      normalized.NormalizerVersion);

    return new AudioCacheKey(
      ResourceKey: resourceKey,
      ContentHash: contentHash,
      VoiceId: voiceId,
      ModelId: modelId,
      NormalizerVersion: normalized.NormalizerVersion);
  }

  private static string BuildObjectKey(AudioTrackScope scope, string resourceKey, string contentHash)
  {
    var prefix = scope switch
    {
      AudioTrackScope.LiturgySection => "liturgy",
      AudioTrackScope.BibleChapter => "bible",
      AudioTrackScope.FreeSample => "samples",
      _ => "audio"
    };

    var safeResource = resourceKey.Replace(':', '/');
    return $"{prefix}/{safeResource}/{contentHash[..16]}.mp3";
  }
}
