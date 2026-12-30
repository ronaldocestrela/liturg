using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Bible.Application.Challenge;

/// <summary>
/// Caso de uso que pré-visualiza ou aplica o recálculo de ritmo por compressão no ciclo ativo (ADR-0053).
/// </summary>
/// <param name="challengeRepository">Repositório de ciclos do desafio bíblico.</param>
/// <param name="textRepository">Repositório de leitura dos pesos em versículos dos capítulos canônicos.</param>
/// <param name="timeProvider">Provedor de relógio UTC.</param>
public sealed class RecalculateBibleChallengePaceCommand(
  IBibleChallengeRepository challengeRepository,
  IBibleTextRepository textRepository,
  TimeProvider timeProvider)
{
  /// <summary>
  /// Executa a pré-visualização (<paramref name="previewOnly"/> = <c>true</c>) ou aplica e persiste
  /// a compressão dos capítulos pendentes em ordem canônica até a data final efetiva.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="newTargetEndDate">Nova data final opcional (obrigatória quando o prazo original já venceu).</param>
  /// <param name="referenceDate">Data local de referência (padrão: data UTC atual).</param>
  /// <param name="previewOnly">Quando <c>true</c>, apenas calcula a prévia sem mutar ou persistir o ciclo.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com o resumo da prévia/recalculo ou falha (ex.: <c>BibleChallenge.DeadlineExpired</c>).</returns>
  public async Task<Result<RecalculatePaceResultDto>> ExecuteAsync(
    Guid userId,
    DateOnly? newTargetEndDate = null,
    DateOnly? referenceDate = null,
    bool previewOnly = false,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<RecalculatePaceResultDto>(BibleErrors.InvalidUserId);
    }

    var activeCycle = await challengeRepository.GetActiveCycleByUserIdAsync(userId, cancellationToken);
    if (activeCycle is null)
    {
      return Result.Failure<RecalculatePaceResultDto>(BibleErrors.ActiveCycleNotFound);
    }

    var weights = await textRepository.GetAllChapterWeightsAsync(cancellationToken);
    if (weights.Count != BibleModule.ExpectedChapterCount)
    {
      return Result.Failure<RecalculatePaceResultDto>(BibleErrors.BibleCatalogNotIngested);
    }

    var nowUtc = timeProvider.GetUtcNow();
    var effectiveReferenceDate = referenceDate ?? DateOnly.FromDateTime(nowUtc.UtcDateTime);

    var outcomeResult = previewOnly
      ? activeCycle.PreviewRecalculation(effectiveReferenceDate, newTargetEndDate, weights)
      : activeCycle.RecalculatePace(effectiveReferenceDate, newTargetEndDate, weights, nowUtc);

    if (outcomeResult.IsFailure)
    {
      return Result.Failure<RecalculatePaceResultDto>(outcomeResult.Error);
    }

    if (!previewOnly)
    {
      var saveResult = await challengeRepository.SaveCycleAsync(activeCycle, cancellationToken);
      if (saveResult.IsFailure)
      {
        return Result.Failure<RecalculatePaceResultDto>(saveResult.Error);
      }
    }

    var outcome = outcomeResult.Value;
    var pendingDays = outcome.ProposedSchedule
      .Skip(outcome.PreservedCompletedDaysCount)
      .ToArray();

    var maxChaptersInSingleDay = pendingDays.Length == 0
      ? 0
      : pendingDays.Max(static d => d.CanonicalChapterIndices.Count);

    return Result.Success(
      new RecalculatePaceResultDto(
        CycleId: activeCycle.Id,
        PreviewOnly: previewOnly,
        ScheduleVersion: activeCycle.CurrentScheduleVersion,
        RecalculationCount: activeCycle.RecalculationCount,
        EffectiveTargetEndDate: outcome.EffectiveTargetEndDate,
        RemainingChapters: outcome.RemainingChapters,
        RemainingDays: outcome.RemainingDays,
        AverageChaptersPerDay: outcome.AverageChaptersPerDay,
        AverageVersesPerDay: outcome.AverageVersesPerDay,
        MaxChaptersInSingleDay: maxChaptersInSingleDay,
        PreservedCompletedDaysCount: outcome.PreservedCompletedDaysCount,
        TargetEndDateChanged: outcome.TargetEndDateChanged));
  }
}
