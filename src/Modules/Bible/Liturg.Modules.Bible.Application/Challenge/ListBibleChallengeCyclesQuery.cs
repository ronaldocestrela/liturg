using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Bible.Application.Challenge;

/// <summary>
/// Caso de uso de consulta que lista o histórico de ciclos concluídos e arquivados do usuário autenticado.
/// </summary>
/// <param name="challengeRepository">Repositório de ciclos do desafio bíblico.</param>
public sealed class ListBibleChallengeCyclesQuery(IBibleChallengeRepository challengeRepository)
{
  /// <summary>
  /// Obtém o histórico de ciclos encerrados (<c>Completed</c> e <c>Archived</c>) em ordem decrescente de início.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com a lista ordenada de ciclos do histórico da conta.</returns>
  public async Task<Result<IReadOnlyList<BibleChallengeCycleSummaryDto>>> ExecuteAsync(
    Guid userId,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<IReadOnlyList<BibleChallengeCycleSummaryDto>>(BibleErrors.InvalidUserId);
    }

    var allCycles = await challengeRepository.ListCyclesByUserIdAsync(userId, cancellationToken);
    var historical = allCycles
      .Where(static c => c.Status != BibleChallengeStatus.Active)
      .OrderByDescending(static c => c.StartedAtUtc)
      .Select(BibleChallengeSnapshotBuilder.ToCycleSummaryDto)
      .ToArray();

    return Result.Success<IReadOnlyList<BibleChallengeCycleSummaryDto>>(Array.AsReadOnly(historical));
  }
}
