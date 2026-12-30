using Liturg.Modules.Audio.Application.Contracts;
using Liturg.Modules.Audio.Application.Queries;
using Liturg.Modules.Audio.Application.Services;
using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Audio.Domain.Normalization;
using Liturg.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Modules.Audio.Application.Commands;

/// <summary>
/// Caso de uso em lote de pré-aquecimento de capítulos do Desafio Bíblico (usado pelo CLI <c>prewarm-bible-audio</c>).
/// Suporta modo <c>--dry-run</c> para estimativa de caracteres e custo sem acionar ElevenLabs/MinIO.
/// </summary>
/// <param name="bibleSource">Porta de leitura de capítulos bíblicos.</param>
/// <param name="normalizer">Normalizador de texto bíblico.</param>
/// <param name="orchestrator">Orquestrador de cache, lock e custo.</param>
/// <param name="chapterQuery">Caso de uso de geração de capítulo individual.</param>
/// <param name="scopeFactory">Fábrica opcional de escopos DI para execução paralela isolada por <c>DbContext</c>.</param>
public sealed class PrewarmBibleAudioCommand(
  IBibleAudioSource bibleSource,
  LiturgicalTextNormalizer normalizer,
  AudioTrackOrchestrator orchestrator,
  GetBibleChapterAudioQuery chapterQuery,
  IServiceScopeFactory? scopeFactory = null)
{
  /// <summary>
  /// Executa a simulação (<paramref name="dryRun"/>) ou pré-geração real dos capítulos canônicos informados.
  /// </summary>
  /// <param name="canonicalIndices">Índices canônicos (1..1301) a processar.</param>
  /// <param name="dryRun">Quando <c>true</c>, apenas normaliza, verifica cache e calcula estimativa de custo.</param>
  /// <param name="maxConcurrency">Paralelismo máximo permitido (limitado a 1..4).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com relatório consolidado do lote.</returns>
  public async Task<Result<AudioPrewarmReportDto>> ExecuteAsync(
    IReadOnlyList<int> canonicalIndices,
    bool dryRun = false,
    int maxConcurrency = 2,
    CancellationToken cancellationToken = default)
  {
    if (canonicalIndices is null || canonicalIndices.Count == 0)
    {
      return Result.Failure<AudioPrewarmReportDto>(AudioErrors.InvalidBibleChapterIndex);
    }

    var distinctIndices = canonicalIndices.Distinct().OrderBy(i => i).ToArray();
    if (distinctIndices.Any(i => i is < 1 or > 1301))
    {
      return Result.Failure<AudioPrewarmReportDto>(AudioErrors.InvalidBibleChapterIndex);
    }

    var totalItems = distinctIndices.Length;
    var cacheHits = 0;
    var synthesized = 0;
    var failed = 0;
    long totalChars = 0;
    var errors = new List<string>();
    var sync = new object();

    if (dryRun)
    {
      foreach (var index in distinctIndices)
      {
        cancellationToken.ThrowIfCancellationRequested();

        var chapterResult = await bibleSource.GetChapterAsync(index, cancellationToken);
        if (chapterResult.IsFailure)
        {
          failed++;
          errors.Add($"capítulo {index}: [{chapterResult.Error.Code}] {chapterResult.Error.Message}");
          continue;
        }

        var chapter = chapterResult.Value;
        var normResult = normalizer.NormalizeBibleChapter(
          chapter.BookAbbreviation,
          chapter.ChapterNumber,
          chapter.Verses);

        if (normResult.IsFailure)
        {
          failed++;
          errors.Add($"capítulo {index}: [{normResult.Error.Code}] {normResult.Error.Message}");
          continue;
        }

        var resourceKey = $"bible:chapter:{chapter.CanonicalIndex}";
        var isCached = await orchestrator.IsCachedReadyAsync(resourceKey, normResult.Value, cancellationToken);
        if (isCached)
        {
          cacheHits++;
        }
        else
        {
          totalChars += normResult.Value.CharacterCount;
        }
      }

      return Result.Success(
        new AudioPrewarmReportDto(
          TotalItems: totalItems,
          CacheHits: cacheHits,
          SynthesizedCount: 0,
          FailedCount: failed,
          TotalCharacters: totalChars,
          EstimatedCostUsd: orchestrator.EstimateCostUsd(totalChars),
          DryRun: true,
          Errors: Array.AsReadOnly(errors.ToArray())));
    }

    // Sem IServiceScopeFactory, executa sequencialmente para evitar acesso concorrente ao mesmo DbContext.
    var effectiveConcurrency = scopeFactory is null ? 1 : Math.Clamp(maxConcurrency, 1, 4);
    using var semaphore = new SemaphoreSlim(effectiveConcurrency, effectiveConcurrency);

    var tasks = distinctIndices.Select(async index =>
    {
      await semaphore.WaitAsync(cancellationToken);
      try
      {
        if (scopeFactory is not null && effectiveConcurrency > 1)
        {
          await using var scope = scopeFactory.CreateAsyncScope();
          var scopedSource = scope.ServiceProvider.GetRequiredService<IBibleAudioSource>();
          var scopedQuery = scope.ServiceProvider.GetRequiredService<GetBibleChapterAudioQuery>();
          await ProcessChapterAsync(index, scopedSource, scopedQuery);
        }
        else
        {
          await ProcessChapterAsync(index, bibleSource, chapterQuery);
        }
      }
      finally
      {
        semaphore.Release();
      }
    });

    await Task.WhenAll(tasks);

    return Result.Success(
      new AudioPrewarmReportDto(
        TotalItems: totalItems,
        CacheHits: cacheHits,
        SynthesizedCount: synthesized,
        FailedCount: failed,
        TotalCharacters: totalChars,
        EstimatedCostUsd: orchestrator.EstimateCostUsd(totalChars),
        DryRun: false,
        Errors: Array.AsReadOnly(errors.ToArray())));

    async Task ProcessChapterAsync(
      int index,
      IBibleAudioSource currentSource,
      GetBibleChapterAudioQuery currentQuery)
    {
      var chapterResult = await currentSource.GetChapterAsync(index, cancellationToken);
      if (chapterResult.IsFailure)
      {
        lock (sync)
        {
          failed++;
          errors.Add($"capítulo {index}: [{chapterResult.Error.Code}] {chapterResult.Error.Message}");
        }

        return;
      }

      var chapter = chapterResult.Value;
      var normResult = normalizer.NormalizeBibleChapter(
        chapter.BookAbbreviation,
        chapter.ChapterNumber,
        chapter.Verses);

      if (normResult.IsFailure)
      {
        lock (sync)
        {
          failed++;
          errors.Add($"capítulo {index}: [{normResult.Error.Code}] {normResult.Error.Message}");
        }

        return;
      }

      var trackResult = await currentQuery.ResolveChapterAsync(
        chapter,
        userId: null,
        triggerSource: TtsTriggerSource.CliPrewarm,
        cancellationToken: cancellationToken);

      lock (sync)
      {
        if (trackResult.IsFailure)
        {
          failed++;
          errors.Add($"capítulo {index}: [{trackResult.Error.Code}] {trackResult.Error.Message}");
        }
        else if (trackResult.Value.CacheHit)
        {
          cacheHits++;
        }
        else
        {
          synthesized++;
          totalChars += normResult.Value.CharacterCount;
        }
      }
    }
  }
}
