using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Bible.Application.Reading;

/// <summary>
/// Caso de uso de consulta que retorna os índices canônicos dos capítulos pertencentes a um intervalo de dias
/// do plano padrão balanceado de 365 dias da Bíblia Católica (usado em pré-aquecimento de áudio pelo CLI).
/// </summary>
/// <param name="textRepository">Repositório de leitura dos pesos dos capítulos canônicos.</param>
public sealed class GetBibleStandardPlanDayRangeQuery(IBibleTextRepository textRepository)
{
  /// <summary>
  /// Resolve os índices canônicos ordenados dos capítulos atribuídos aos dias <paramref name="fromDay"/> até <paramref name="toDay"/>
  /// no cronograma padrão de 365 dias.
  /// </summary>
  /// <param name="fromDay">Dia inicial inclusivo (1 a 365).</param>
  /// <param name="toDay">Dia final inclusivo (1 a 365, maior ou igual a <paramref name="fromDay"/>).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com a lista ordenada de índices canônicos ou erro de validação.</returns>
  public async Task<Result<IReadOnlyList<int>>> ExecuteAsync(
    int fromDay,
    int toDay,
    CancellationToken cancellationToken = default)
  {
    if (fromDay < 1 || toDay < fromDay || toDay > BibleModule.DefaultPlanDays)
    {
      return Result.Failure<IReadOnlyList<int>>(BibleErrors.InvalidDayNumber);
    }

    var weights = await textRepository.GetAllChapterWeightsAsync(cancellationToken);
    if (weights.Count == 0)
    {
      return Result.Failure<IReadOnlyList<int>>(BibleErrors.ChapterNotFound);
    }

    var planResult = BibleReadingPlanScheduler.Schedule(weights, BibleModule.DefaultPlanDays);
    if (planResult.IsFailure)
    {
      return Result.Failure<IReadOnlyList<int>>(planResult.Error);
    }

    var indices = planResult.Value.Days
      .Where(d => d.DayNumber >= fromDay && d.DayNumber <= toDay)
      .SelectMany(d => d.CanonicalChapterIndices)
      .Distinct()
      .OrderBy(i => i)
      .ToArray();

    return Result.Success<IReadOnlyList<int>>(indices);
  }
}
