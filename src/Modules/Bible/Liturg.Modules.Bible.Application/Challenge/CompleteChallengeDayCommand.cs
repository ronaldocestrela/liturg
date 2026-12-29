using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Bible.Application.Challenge;

/// <summary>
/// Caso de uso transacional que conclui todos os capítulos pendentes de um dia específico do cronograma atual.
/// </summary>
/// <param name="challengeRepository">Repositório de ciclos do desafio bíblico.</param>
/// <param name="timeProvider">Provedor de relógio UTC.</param>
public sealed class CompleteChallengeDayCommand(
  IBibleChallengeRepository challengeRepository,
  TimeProvider timeProvider)
{
  /// <summary>
  /// Conclui em lote todos os capítulos pendentes do dia informado de forma idempotente.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="dayNumber">Número do dia no cronograma atual (<c>&gt;= 1</c>).</param>
  /// <param name="completedOnDate">Data local de referência da leitura (padrão: data UTC atual).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com os capítulos recém-marcados e o progresso atualizado do ciclo.</returns>
  public async Task<Result<CompleteChallengeDayResultDto>> ExecuteAsync(
    Guid userId,
    int dayNumber,
    DateOnly? completedOnDate = null,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<CompleteChallengeDayResultDto>(BibleErrors.InvalidUserId);
    }

    if (dayNumber <= 0)
    {
      return Result.Failure<CompleteChallengeDayResultDto>(BibleErrors.InvalidDayNumber);
    }

    var activeCycle = await challengeRepository.GetActiveCycleByUserIdAsync(userId, cancellationToken);
    if (activeCycle is null)
    {
      return Result.Failure<CompleteChallengeDayResultDto>(BibleErrors.ActiveCycleNotFound);
    }

    var nowUtc = timeProvider.GetUtcNow();
    var effectiveDate = completedOnDate ?? DateOnly.FromDateTime(nowUtc.UtcDateTime);

    var mutationResult = activeCycle.CompleteDay(dayNumber, effectiveDate, nowUtc);
    if (mutationResult.IsFailure)
    {
      return Result.Failure<CompleteChallengeDayResultDto>(mutationResult.Error);
    }

    var mutation = mutationResult.Value;
    if (mutation.NewlyCompletedChapterIndices.Count > 0 || mutation.CycleCompletedNow)
    {
      var saveResult = await challengeRepository.SaveCycleAsync(activeCycle, cancellationToken);
      if (saveResult.IsFailure)
      {
        return Result.Failure<CompleteChallengeDayResultDto>(saveResult.Error);
      }
    }

    var completedChapters = activeCycle.Completions.Count;

    return Result.Success(
      new CompleteChallengeDayResultDto(
        CycleId: activeCycle.Id,
        DayNumber: mutation.DayNumber,
        NewlyCompletedChapterIndices: mutation.NewlyCompletedChapterIndices,
        DayJustCompleted: mutation.DayCompletedNow,
        CompletedChapters: completedChapters,
        TotalChapters: BibleModule.ExpectedChapterCount,
        CompletionPercentage: BibleChallengeSnapshotBuilder.ComputePercentage(
          completedChapters,
          BibleModule.ExpectedChapterCount),
        CycleStatus: mutation.CycleStatus.ToString(),
        CycleJustCompleted: mutation.CycleCompletedNow));
  }
}
