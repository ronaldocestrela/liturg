using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Bible.Application.Challenge;

/// <summary>
/// Caso de uso que marca ou desmarca de forma idempotente a conclusão de um capítulo canônico no ciclo ativo.
/// </summary>
/// <param name="challengeRepository">Repositório de ciclos do desafio bíblico.</param>
/// <param name="timeProvider">Provedor de relógio UTC.</param>
public sealed class SetChapterCompletionCommand(
  IBibleChallengeRepository challengeRepository,
  TimeProvider timeProvider)
{
  /// <summary>
  /// Atualiza o estado de conclusão de um capítulo individual, concluindo o ciclo automaticamente ao atingir 1.301 capítulos.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="canonicalIndex">Índice canônico global do capítulo (1 a 1.301).</param>
  /// <param name="isCompleted"><c>true</c> para marcar como concluído; <c>false</c> para desmarcar.</param>
  /// <param name="completedOnDate">Data local de referência da leitura (padrão: data UTC atual).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com o resumo atualizado do capítulo, do dia e do ciclo.</returns>
  public async Task<Result<ChapterCompletionUpdateDto>> ExecuteAsync(
    Guid userId,
    int canonicalIndex,
    bool isCompleted,
    DateOnly? completedOnDate = null,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<ChapterCompletionUpdateDto>(BibleErrors.InvalidUserId);
    }

    if (canonicalIndex is < 1 or > BibleModule.ExpectedChapterCount)
    {
      return Result.Failure<ChapterCompletionUpdateDto>(BibleErrors.InvalidCanonicalChapterIndex);
    }

    var activeCycle = await challengeRepository.GetActiveCycleByUserIdAsync(userId, cancellationToken);
    if (activeCycle is null)
    {
      return Result.Failure<ChapterCompletionUpdateDto>(BibleErrors.ActiveCycleNotFound);
    }

    var nowUtc = timeProvider.GetUtcNow();
    var effectiveDate = completedOnDate ?? DateOnly.FromDateTime(nowUtc.UtcDateTime);

    var mutationResult = activeCycle.SetChapterCompletion(canonicalIndex, isCompleted, effectiveDate, nowUtc);
    if (mutationResult.IsFailure)
    {
      return Result.Failure<ChapterCompletionUpdateDto>(mutationResult.Error);
    }

    var mutation = mutationResult.Value;
    if (!mutation.WasAlreadyInRequestedState || mutation.CycleCompletedNow)
    {
      var saveResult = await challengeRepository.SaveCycleAsync(activeCycle, cancellationToken);
      if (saveResult.IsFailure)
      {
        return Result.Failure<ChapterCompletionUpdateDto>(saveResult.Error);
      }
    }

    var completedChapters = activeCycle.Completions.Count;
    var completion = activeCycle.Completions.FirstOrDefault(c => c.CanonicalChapterIndex == canonicalIndex);

    return Result.Success(
      new ChapterCompletionUpdateDto(
        CycleId: activeCycle.Id,
        CanonicalIndex: mutation.CanonicalChapterIndex,
        IsCompleted: mutation.IsCompleted,
        CompletedOnDate: completion?.CompletedOnDate,
        AssociatedDayNumber: mutation.AffectedDayNumber,
        AssociatedDayCompleted: mutation.AffectedDayIsCompleted,
        DayJustCompleted: mutation.AffectedDayCompletedNow,
        CompletedChapters: completedChapters,
        TotalChapters: BibleModule.ExpectedChapterCount,
        CompletionPercentage: BibleChallengeSnapshotBuilder.ComputePercentage(
          completedChapters,
          BibleModule.ExpectedChapterCount),
        CycleStatus: mutation.CycleStatus.ToString(),
        CycleJustCompleted: mutation.CycleCompletedNow));
  }
}
