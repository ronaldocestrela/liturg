using System.Globalization;
using Liturg.Modules.Audio.Application.Contracts;
using Liturg.Modules.Audio.Application.Services;
using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Audio.Domain.Normalization;
using Liturg.SharedKernel;

namespace Liturg.Modules.Audio.Application.Commands;

/// <summary>
/// Comando administrativo do Backoffice que invalida e re-gera uma faixa específica de áudio
/// (Liturgia da Palavra ou Capítulo da Bíblia) no provedor TTS e no MinIO (Fase 5).
/// </summary>
/// <param name="liturgySource">Porta de leitura das seções da Liturgia da Palavra.</param>
/// <param name="bibleSource">Porta de leitura de capítulos bíblicos.</param>
/// <param name="normalizer">Normalizador litúrgico e bíblico.</param>
/// <param name="orchestrator">Orquestrador de síntese e armazenamento.</param>
public sealed class RegenerateAudioTrackCommand(
  ILiturgyAudioSource liturgySource,
  IBibleAudioSource bibleSource,
  LiturgicalTextNormalizer normalizer,
  AudioTrackOrchestrator orchestrator)
{
  private const int MaxCanonicalChapterIndex = 1301;

  /// <summary>
  /// Re-gera a faixa identificada por <paramref name="resourceKey"/> (<c>liturgy:yyyy-MM-dd:secao</c> ou <c>bible:chapter:N</c>).
  /// </summary>
  /// <param name="resourceKey">Chave canônica do recurso a invalidar e re-gerar.</param>
  /// <param name="operatorUserId">Identificador do operador administrativo solicitante.</param>
  /// <param name="forceRefreshLiturgy">Quando <c>true</c> e o recurso for litúrgico, atualiza o texto da liturgia ao vivo antes da síntese.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com a nova faixa pronta e Presigned URL, ou erro tipado.</returns>
  public async Task<Result<AudioTrackPlaybackDto>> ExecuteAsync(
    string? resourceKey,
    Guid? operatorUserId,
    bool forceRefreshLiturgy = true,
    CancellationToken cancellationToken = default)
  {
    if (string.IsNullOrWhiteSpace(resourceKey))
    {
      return Result.Failure<AudioTrackPlaybackDto>(AudioErrors.InvalidResourceKey);
    }

    var trimmed = resourceKey.Trim();
    var parts = trimmed.Split(':', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    if (parts.Length == 3 && string.Equals(parts[0], "liturgy", StringComparison.OrdinalIgnoreCase))
    {
      return await RegenerateLiturgySectionAsync(parts[1], parts[2], operatorUserId, forceRefreshLiturgy, cancellationToken);
    }

    if (parts.Length == 3
      && string.Equals(parts[0], "bible", StringComparison.OrdinalIgnoreCase)
      && string.Equals(parts[1], "chapter", StringComparison.OrdinalIgnoreCase))
    {
      return await RegenerateBibleChapterAsync(parts[2], operatorUserId, cancellationToken);
    }

    return Result.Failure<AudioTrackPlaybackDto>(AudioErrors.InvalidResourceKey);
  }

  private async Task<Result<AudioTrackPlaybackDto>> RegenerateLiturgySectionAsync(
    string datePart,
    string sectionPart,
    Guid? operatorUserId,
    bool forceRefreshLiturgy,
    CancellationToken cancellationToken)
  {
    if (!DateOnly.TryParseExact(datePart, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
    {
      return Result.Failure<AudioTrackPlaybackDto>(AudioErrors.InvalidLiturgyDate);
    }

    var sectionSlug = sectionPart.ToLowerInvariant();
    if (sectionSlug is not ("first-reading" or "psalm" or "second-reading" or "gospel"))
    {
      return Result.Failure<AudioTrackPlaybackDto>(AudioErrors.InvalidResourceKey);
    }

    var liturgyResult = await liturgySource.GetLiturgyWordAsync(date, forceRefreshLiturgy, cancellationToken);
    if (liturgyResult.IsFailure)
    {
      return Result.Failure<AudioTrackPlaybackDto>(liturgyResult.Error);
    }

    var source = liturgyResult.Value;
    var dateKey = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    var canonicalResourceKey = $"liturgy:{dateKey}:{sectionSlug}";

    Result<NormalizedNarrationText> normalizedResult;
    string sectionKey;
    string title;

    switch (sectionSlug)
    {
      case "first-reading":
        normalizedResult = normalizer.NormalizeLiturgyReading(
          source.FirstReading.Section,
          source.FirstReading.Reference,
          source.FirstReading.Title,
          source.FirstReading.Text);
        sectionKey = nameof(LiturgyAudioSectionKind.FirstReading);
        title = FormatReadingTitle("Primeira Leitura", source.FirstReading.Reference);
        break;

      case "psalm":
        normalizedResult = normalizer.NormalizeLiturgyPsalm(
          source.Psalm.Reference,
          source.Psalm.Refrain,
          source.Psalm.Text);
        sectionKey = nameof(LiturgyAudioSectionKind.Psalm);
        title = FormatReadingTitle("Salmo Responsorial", source.Psalm.Reference);
        break;

      case "second-reading":
        if (source.SecondReading is null)
        {
          return Result.Failure<AudioTrackPlaybackDto>(AudioErrors.TrackNotFound);
        }

        normalizedResult = normalizer.NormalizeLiturgyReading(
          source.SecondReading.Section,
          source.SecondReading.Reference,
          source.SecondReading.Title,
          source.SecondReading.Text);
        sectionKey = nameof(LiturgyAudioSectionKind.SecondReading);
        title = FormatReadingTitle("Segunda Leitura", source.SecondReading.Reference);
        break;

      case "gospel":
        normalizedResult = normalizer.NormalizeLiturgyReading(
          source.Gospel.Section,
          source.Gospel.Reference,
          source.Gospel.Title,
          source.Gospel.Text);
        sectionKey = nameof(LiturgyAudioSectionKind.Gospel);
        title = FormatReadingTitle("Evangelho", source.Gospel.Reference);
        break;

      default:
        return Result.Failure<AudioTrackPlaybackDto>(AudioErrors.InvalidResourceKey);
    }

    if (normalizedResult.IsFailure)
    {
      return Result.Failure<AudioTrackPlaybackDto>(normalizedResult.Error);
    }

    return await orchestrator.RegenerateAsync(
      new ResolveAudioTrackRequest(
        Scope: AudioTrackScope.LiturgySection,
        ResourceKey: canonicalResourceKey,
        SectionKey: sectionKey,
        Title: title,
        Normalized: normalizedResult.Value,
        TriggerSource: TtsTriggerSource.BackofficeRegenerate,
        UserId: operatorUserId),
      cancellationToken);
  }

  private async Task<Result<AudioTrackPlaybackDto>> RegenerateBibleChapterAsync(
    string chapterIndexPart,
    Guid? operatorUserId,
    CancellationToken cancellationToken)
  {
    if (!int.TryParse(chapterIndexPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out var canonicalIndex)
      || canonicalIndex is < 1 or > MaxCanonicalChapterIndex)
    {
      return Result.Failure<AudioTrackPlaybackDto>(AudioErrors.InvalidBibleChapterIndex);
    }

    var chapterResult = await bibleSource.GetChapterAsync(canonicalIndex, cancellationToken);
    if (chapterResult.IsFailure)
    {
      return Result.Failure<AudioTrackPlaybackDto>(chapterResult.Error);
    }

    var chapter = chapterResult.Value;
    var normalizedResult = normalizer.NormalizeBibleChapter(
      chapter.BookAbbreviation,
      chapter.ChapterNumber,
      chapter.Verses);

    if (normalizedResult.IsFailure)
    {
      return Result.Failure<AudioTrackPlaybackDto>(normalizedResult.Error);
    }

    return await orchestrator.RegenerateAsync(
      new ResolveAudioTrackRequest(
        Scope: AudioTrackScope.BibleChapter,
        ResourceKey: $"bible:chapter:{chapter.CanonicalIndex}",
        SectionKey: $"chapter-{chapter.CanonicalIndex}",
        Title: $"{chapter.BookName} {chapter.ChapterNumber}",
        Normalized: normalizedResult.Value,
        TriggerSource: TtsTriggerSource.BackofficeRegenerate,
        UserId: operatorUserId),
      cancellationToken);
  }

  private static string FormatReadingTitle(string label, string? reference) =>
    string.IsNullOrWhiteSpace(reference) ? label : $"{label} ({reference.Trim()})";
}
