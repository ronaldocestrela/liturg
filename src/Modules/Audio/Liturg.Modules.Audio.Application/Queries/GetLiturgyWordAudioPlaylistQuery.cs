using System.Globalization;
using Liturg.Modules.Audio.Application.Contracts;
using Liturg.Modules.Audio.Application.Services;
using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Audio.Domain.Normalization;
using Liturg.SharedKernel;

namespace Liturg.Modules.Audio.Application.Queries;

/// <summary>
/// Caso de uso de consulta que resolve (cache-first + single-flight) a playlist da Liturgia da Palavra para uma data (ADR-0055 e ADR-0056).
/// </summary>
/// <param name="liturgySource">Porta de leitura das seções da Liturgia da Palavra.</param>
/// <param name="normalizer">Normalizador litúrgico puro.</param>
/// <param name="orchestrator">Orquestrador de cache, lock single-flight, guardrails e Presigned URLs.</param>
public sealed class GetLiturgyWordAudioPlaylistQuery(
  ILiturgyAudioSource liturgySource,
  LiturgicalTextNormalizer normalizer,
  AudioTrackOrchestrator orchestrator)
{
  /// <summary>
  /// Obtém a playlist ordenada da Liturgia da Palavra (<c>FirstReading</c>, <c>Psalm</c>, <c>SecondReading?</c> e <c>Gospel</c>).
  /// </summary>
  /// <param name="date">Data litúrgica solicitada.</param>
  /// <param name="userId">Identificador do usuário assinante (ou <c>null</c> quando disparado por job).</param>
  /// <param name="triggerSource">Origem operacional da execução (padrão <see cref="TtsTriggerSource.OnDemand"/>).</param>
  /// <param name="forceRefreshLiturgy">Quando <c>true</c>, força atualização ao vivo da liturgia antes da síntese.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com a playlist da Liturgia da Palavra ou erro tipado.</returns>
  public async Task<Result<LiturgyWordAudioPlaylistDto>> ExecuteAsync(
    DateOnly date,
    Guid? userId,
    TtsTriggerSource triggerSource = TtsTriggerSource.OnDemand,
    bool forceRefreshLiturgy = false,
    CancellationToken cancellationToken = default)
  {
    var liturgyResult = await liturgySource.GetLiturgyWordAsync(date, forceRefreshLiturgy, cancellationToken);
    if (liturgyResult.IsFailure)
    {
      return Result.Failure<LiturgyWordAudioPlaylistDto>(liturgyResult.Error);
    }

    var source = liturgyResult.Value;
    var dateKey = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    var tracks = new List<AudioTrackPlaybackDto>(source.SecondReading is null ? 3 : 4);

    // 1. Primeira Leitura
    var first = await ResolveReadingSectionAsync(
      dateKey,
      "first-reading",
      nameof(LiturgyAudioSectionKind.FirstReading),
      FormatReadingTitle("Primeira Leitura", source.FirstReading.Reference),
      source.FirstReading,
      triggerSource,
      userId,
      cancellationToken);
    if (first.IsFailure)
    {
      return Result.Failure<LiturgyWordAudioPlaylistDto>(first.Error);
    }

    tracks.Add(first.Value);

    // 2. Salmo Responsorial
    var psalmNorm = normalizer.NormalizeLiturgyPsalm(
      source.Psalm.Reference,
      source.Psalm.Refrain,
      source.Psalm.Text);
    if (psalmNorm.IsFailure)
    {
      return Result.Failure<LiturgyWordAudioPlaylistDto>(psalmNorm.Error);
    }

    var psalm = await orchestrator.ResolveOrGenerateAsync(
      new ResolveAudioTrackRequest(
        Scope: AudioTrackScope.LiturgySection,
        ResourceKey: $"liturgy:{dateKey}:psalm",
        SectionKey: nameof(LiturgyAudioSectionKind.Psalm),
        Title: FormatReadingTitle("Salmo Responsorial", source.Psalm.Reference),
        Normalized: psalmNorm.Value,
        TriggerSource: triggerSource,
        UserId: userId),
      cancellationToken);
    if (psalm.IsFailure)
    {
      return Result.Failure<LiturgyWordAudioPlaylistDto>(psalm.Error);
    }

    tracks.Add(psalm.Value);

    // 3. Segunda Leitura (quando houver)
    if (source.SecondReading is not null)
    {
      var second = await ResolveReadingSectionAsync(
        dateKey,
        "second-reading",
        nameof(LiturgyAudioSectionKind.SecondReading),
        FormatReadingTitle("Segunda Leitura", source.SecondReading.Reference),
        source.SecondReading,
        triggerSource,
        userId,
        cancellationToken);
      if (second.IsFailure)
      {
        return Result.Failure<LiturgyWordAudioPlaylistDto>(second.Error);
      }

      tracks.Add(second.Value);
    }

    // 4. Evangelho
    var gospel = await ResolveReadingSectionAsync(
      dateKey,
      "gospel",
      nameof(LiturgyAudioSectionKind.Gospel),
      FormatReadingTitle("Evangelho", source.Gospel.Reference),
      source.Gospel,
      triggerSource,
      userId,
      cancellationToken);
    if (gospel.IsFailure)
    {
      return Result.Failure<LiturgyWordAudioPlaylistDto>(gospel.Error);
    }

    tracks.Add(gospel.Value);

    return Result.Success(
      new LiturgyWordAudioPlaylistDto(
        DateKey: dateKey,
        CelebrationTitle: source.CelebrationTitle,
        Tracks: Array.AsReadOnly(tracks.ToArray())));
  }

  private async Task<Result<AudioTrackPlaybackDto>> ResolveReadingSectionAsync(
    string dateKey,
    string resourceSuffix,
    string sectionKey,
    string title,
    LiturgyReadingAudioInput input,
    TtsTriggerSource triggerSource,
    Guid? userId,
    CancellationToken cancellationToken)
  {
    var normalized = normalizer.NormalizeLiturgyReading(
      input.Section,
      input.Reference,
      input.Title,
      input.Text);

    if (normalized.IsFailure)
    {
      return Result.Failure<AudioTrackPlaybackDto>(normalized.Error);
    }

    return await orchestrator.ResolveOrGenerateAsync(
      new ResolveAudioTrackRequest(
        Scope: AudioTrackScope.LiturgySection,
        ResourceKey: $"liturgy:{dateKey}:{resourceSuffix}",
        SectionKey: sectionKey,
        Title: title,
        Normalized: normalized.Value,
        TriggerSource: triggerSource,
        UserId: userId),
      cancellationToken);
  }

  private static string FormatReadingTitle(string label, string? reference) =>
    string.IsNullOrWhiteSpace(reference) ? label : $"{label} ({reference.Trim()})";
}
