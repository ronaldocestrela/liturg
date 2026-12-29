using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Bible.Application.Challenge;

/// <summary>
/// Caso de uso de consulta que retorna a visão consolidada do ciclo ativo do Desafio da Bíblia em 1 Ano,
/// incluindo leitura do dia, ritmo, sequência (<i>streak</i>), progresso por livro e Testamento e resumo do histórico.
/// </summary>
/// <param name="challengeRepository">Repositório de ciclos do desafio bíblico.</param>
/// <param name="textRepository">Repositório de leitura do catálogo canônico da Bíblia.</param>
/// <param name="timeProvider">Provedor de relógio UTC.</param>
public sealed class GetActiveBibleChallengeQuery(
  IBibleChallengeRepository challengeRepository,
  IBibleTextRepository textRepository,
  TimeProvider timeProvider)
{
  /// <summary>
  /// Obtém o estado consolidado do desafio para o usuário autenticado.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="referenceDate">Data local de referência (padrão: data UTC atual).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com <see cref="ActiveBibleChallengeDto"/> (inclusive quando <c>HasActiveChallenge</c> é <c>false</c>).</returns>
  public async Task<Result<ActiveBibleChallengeDto>> ExecuteAsync(
    Guid userId,
    DateOnly? referenceDate = null,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<ActiveBibleChallengeDto>(BibleErrors.InvalidUserId);
    }

    var userCycles = await challengeRepository.ListCyclesByUserIdAsync(userId, cancellationToken);
    if (userCycles.Count == 0)
    {
      return Result.Success(BibleChallengeSnapshotBuilder.BuildNoActiveChallengeDto(userCycles));
    }

    var allCyclesDetailed = await challengeRepository.ListCyclesWithDetailsByUserIdAsync(userId, cancellationToken);
    var books = await textRepository.GetAllBooksAsync(cancellationToken);
    var catalog = await textRepository.GetChapterCatalogAsync(cancellationToken);
    var allTimeAchievements = BibleChallengeMetricsCalculator.CalculateAllTimeAchievements(
      allCyclesDetailed,
      books,
      catalog);

    var activeCycle = allCyclesDetailed.FirstOrDefault(c => c.Status == BibleChallengeStatus.Active)
      ?? await challengeRepository.GetActiveCycleByUserIdAsync(userId, cancellationToken);

    if (activeCycle is null)
    {
      return Result.Success(
        BibleChallengeSnapshotBuilder.BuildNoActiveChallengeDto(userCycles, allTimeAchievements));
    }

    var resolvedReferenceDate = referenceDate ?? DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

    var snapshot = BibleChallengeSnapshotBuilder.BuildActiveChallengeDto(
      activeCycle,
      resolvedReferenceDate,
      books,
      catalog,
      userCycles,
      allTimeAchievements);

    return Result.Success(snapshot);
  }
}
