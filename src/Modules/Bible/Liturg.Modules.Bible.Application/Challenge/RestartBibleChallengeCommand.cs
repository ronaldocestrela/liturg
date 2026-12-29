using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Bible.Application.Challenge;

/// <summary>
/// Caso de uso que arquiva o ciclo ativo atual (quando existir) e inicia um novo ciclo de 365 dias em transação única.
/// </summary>
/// <param name="challengeRepository">Repositório de ciclos do desafio bíblico.</param>
/// <param name="textRepository">Repositório de leitura do catálogo canônico da Bíblia.</param>
/// <param name="timeProvider">Provedor de relógio UTC.</param>
public sealed class RestartBibleChallengeCommand(
  IBibleChallengeRepository challengeRepository,
  IBibleTextRepository textRepository,
  TimeProvider timeProvider)
{
  /// <summary>
  /// Arquiva o ciclo ativo anterior e cria um novo ciclo ativo preservando o histórico da conta.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="startDate">Data de início do novo ciclo (padrão: data de referência ou data UTC atual).</param>
  /// <param name="referenceDate">Data local de referência para cálculo inicial de ritmo e leitura de hoje.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com o identificador do ciclo arquivado e a visão consolidada do novo ciclo.</returns>
  public async Task<Result<RestartBibleChallengeResultDto>> ExecuteAsync(
    Guid userId,
    DateOnly? startDate = null,
    DateOnly? referenceDate = null,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<RestartBibleChallengeResultDto>(BibleErrors.InvalidUserId);
    }

    var nowUtc = timeProvider.GetUtcNow();
    var todayUtc = DateOnly.FromDateTime(nowUtc.UtcDateTime);
    var resolvedReferenceDate = referenceDate ?? todayUtc;
    var resolvedStartDate = startDate ?? resolvedReferenceDate;

    var weights = await textRepository.GetAllChapterWeightsAsync(cancellationToken);
    if (weights.Count != BibleModule.ExpectedChapterCount)
    {
      return Result.Failure<RestartBibleChallengeResultDto>(BibleErrors.BibleCatalogNotIngested);
    }

    var activeCycle = await challengeRepository.GetActiveCycleByUserIdAsync(userId, cancellationToken);
    if (activeCycle is not null)
    {
      var archiveResult = activeCycle.Archive(nowUtc);
      if (archiveResult.IsFailure)
      {
        return Result.Failure<RestartBibleChallengeResultDto>(archiveResult.Error);
      }
    }

    var newCycleResult = BibleChallengeCycle.Start(userId, resolvedStartDate, weights, nowUtc);
    if (newCycleResult.IsFailure)
    {
      return Result.Failure<RestartBibleChallengeResultDto>(newCycleResult.Error);
    }

    var persistResult = await challengeRepository.ArchiveAndStartNewCycleAsync(
      activeCycle,
      newCycleResult.Value,
      cancellationToken);

    if (persistResult.IsFailure)
    {
      return Result.Failure<RestartBibleChallengeResultDto>(persistResult.Error);
    }

    var books = await textRepository.GetAllBooksAsync(cancellationToken);
    var catalog = await textRepository.GetChapterCatalogAsync(cancellationToken);
    var userCycles = await challengeRepository.ListCyclesByUserIdAsync(userId, cancellationToken);
    var allCyclesDetailed = await challengeRepository.ListCyclesWithDetailsByUserIdAsync(userId, cancellationToken);
    var allTimeAchievements = BibleChallengeMetricsCalculator.CalculateAllTimeAchievements(
      allCyclesDetailed,
      books,
      catalog);

    var snapshot = BibleChallengeSnapshotBuilder.BuildActiveChallengeDto(
      newCycleResult.Value,
      resolvedReferenceDate,
      books,
      catalog,
      userCycles,
      allTimeAchievements);

    return Result.Success(
      new RestartBibleChallengeResultDto(
        ArchivedCycleId: activeCycle?.Id,
        NewChallenge: snapshot));
  }
}
