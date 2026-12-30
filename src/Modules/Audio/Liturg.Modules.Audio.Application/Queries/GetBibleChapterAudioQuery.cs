using Liturg.Modules.Audio.Application.Contracts;
using Liturg.Modules.Audio.Application.Services;
using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Audio.Domain.Normalization;
using Liturg.SharedKernel;

namespace Liturg.Modules.Audio.Application.Queries;

/// <summary>
/// Caso de uso de consulta que resolve (cache-first + lazy single-flight) a faixa de áudio de um capítulo canônico da Bíblia.
/// </summary>
/// <param name="bibleSource">Porta de leitura de capítulos bíblicos.</param>
/// <param name="normalizer">Normalizador de texto bíblico.</param>
/// <param name="orchestrator">Orquestrador de cache, lock, guardrails e Presigned URLs.</param>
public sealed class GetBibleChapterAudioQuery(
  IBibleAudioSource bibleSource,
  LiturgicalTextNormalizer normalizer,
  AudioTrackOrchestrator orchestrator)
{
  private const int MaxCanonicalChapterIndex = 1301;

  /// <summary>
  /// Obtém ou gera sob demanda o áudio de um capítulo bíblico identificado por <paramref name="canonicalIndex"/>.
  /// </summary>
  /// <param name="canonicalIndex">Índice canônico global do capítulo (1 a 1.301).</param>
  /// <param name="userId">Identificador do assinante (ou <c>null</c> para CLI).</param>
  /// <param name="triggerSource">Origem operacional da chamada.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com a faixa pronta e Presigned URL ou erro tipado.</returns>
  public async Task<Result<AudioTrackPlaybackDto>> ExecuteAsync(
    int canonicalIndex,
    Guid? userId,
    TtsTriggerSource triggerSource = TtsTriggerSource.OnDemand,
    CancellationToken cancellationToken = default)
  {
    if (canonicalIndex is < 1 or > MaxCanonicalChapterIndex)
    {
      return Result.Failure<AudioTrackPlaybackDto>(AudioErrors.InvalidBibleChapterIndex);
    }

    var chapterResult = await bibleSource.GetChapterAsync(canonicalIndex, cancellationToken);
    if (chapterResult.IsFailure)
    {
      return Result.Failure<AudioTrackPlaybackDto>(chapterResult.Error);
    }

    return await ResolveChapterAsync(chapterResult.Value, userId, triggerSource, cancellationToken);
  }

  /// <summary>
  /// Resolve ou gera a faixa de áudio a partir de um <see cref="BibleChapterAudioSource"/> já carregado.
  /// </summary>
  internal async Task<Result<AudioTrackPlaybackDto>> ResolveChapterAsync(
    BibleChapterAudioSource chapter,
    Guid? userId,
    TtsTriggerSource triggerSource,
    CancellationToken cancellationToken)
  {
    var normalized = normalizer.NormalizeBibleChapter(
      chapter.BookAbbreviation,
      chapter.ChapterNumber,
      chapter.Verses);

    if (normalized.IsFailure)
    {
      return Result.Failure<AudioTrackPlaybackDto>(normalized.Error);
    }

    return await orchestrator.ResolveOrGenerateAsync(
      new ResolveAudioTrackRequest(
        Scope: AudioTrackScope.BibleChapter,
        ResourceKey: $"bible:chapter:{chapter.CanonicalIndex}",
        SectionKey: $"chapter-{chapter.CanonicalIndex}",
        Title: $"{chapter.BookName} {chapter.ChapterNumber}",
        Normalized: normalized.Value,
        TriggerSource: triggerSource,
        UserId: userId),
      cancellationToken);
  }
}
