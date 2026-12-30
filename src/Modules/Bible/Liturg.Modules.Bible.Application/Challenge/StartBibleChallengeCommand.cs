using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Bible.Application.Challenge;

/// <summary>
/// Caso de uso que inicia um novo ciclo ativo do Desafio da Bíblia em 1 Ano para o usuário autenticado.
/// </summary>
/// <param name="challengeRepository">Repositório de ciclos do desafio bíblico.</param>
/// <param name="textRepository">Repositório de leitura do catálogo canônico da Bíblia.</param>
/// <param name="timeProvider">Provedor de relógio UTC.</param>
public sealed class StartBibleChallengeCommand(
  IBibleChallengeRepository challengeRepository,
  IBibleTextRepository textRepository,
  TimeProvider timeProvider)
{
  /// <summary>
  /// Cria e persiste um novo ciclo ativo de 365 dias distribuindo os 1.301 capítulos canônicos.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="startDate">Data de início desejada (padrão: data de referência ou data UTC atual).</param>
  /// <param name="referenceDate">Data local de referência para cálculo inicial de ritmo e leitura de hoje.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com a visão consolidada do ciclo iniciado ou erro previsível.</returns>
  public async Task<Result<ActiveBibleChallengeDto>> ExecuteAsync(
    Guid userId,
    DateOnly? startDate = null,
    DateOnly? referenceDate = null,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<ActiveBibleChallengeDto>(BibleErrors.InvalidUserId);
    }

    var existingActive = await challengeRepository.GetActiveCycleByUserIdAsync(userId, cancellationToken);
    if (existingActive is not null)
    {
      return Result.Failure<ActiveBibleChallengeDto>(BibleErrors.ActiveCycleAlreadyExists);
    }

    var nowUtc = timeProvider.GetUtcNow();
    var todayUtc = DateOnly.FromDateTime(nowUtc.UtcDateTime);
    var resolvedReferenceDate = referenceDate ?? todayUtc;
    var resolvedStartDate = startDate ?? resolvedReferenceDate;

    var weights = await textRepository.GetAllChapterWeightsAsync(cancellationToken);
    if (weights.Count != BibleModule.ExpectedChapterCount)
    {
      return Result.Failure<ActiveBibleChallengeDto>(BibleErrors.BibleCatalogNotIngested);
    }

    var cycleResult = BibleChallengeCycle.Start(userId, resolvedStartDate, weights, nowUtc);
    if (cycleResult.IsFailure)
    {
      return Result.Failure<ActiveBibleChallengeDto>(cycleResult.Error);
    }

    var addResult = await challengeRepository.AddCycleAsync(cycleResult.Value, cancellationToken);
    if (addResult.IsFailure)
    {
      return Result.Failure<ActiveBibleChallengeDto>(addResult.Error);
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
      cycleResult.Value,
      resolvedReferenceDate,
      books,
      catalog,
      userCycles,
      allTimeAchievements);

    return Result.Success(snapshot);
  }
}
