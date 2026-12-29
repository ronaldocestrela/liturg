using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Bible.Application.Challenge;

/// <summary>
/// Caso de uso de consulta que retorna os dias do cronograma do ciclo ativo com suporte a filtro de status e paginação opcional.
/// </summary>
/// <param name="challengeRepository">Repositório de ciclos do desafio bíblico.</param>
/// <param name="textRepository">Repositório de catálogo leve dos capítulos canônicos.</param>
public sealed class GetBibleChallengeScheduleQuery(
  IBibleChallengeRepository challengeRepository,
  IBibleTextRepository textRepository)
{
  private static readonly Error InvalidSchedulePagination = new(
    "BibleChallenge.InvalidSchedulePagination",
    "Os parâmetros de paginação do cronograma devem possuir página >= 1 e tamanho entre 1 e 365.",
    ErrorType.Validation);

  private static readonly Error InvalidScheduleStatusFilter = new(
    "BibleChallenge.InvalidScheduleStatusFilter",
    "O filtro de status do cronograma deve ser 'todos', 'pendentes' ou 'concluidos'.",
    ErrorType.Validation);

  /// <summary>
  /// Obtém a lista completa ou paginada dos dias do cronograma do ciclo ativo.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="page">Número da página (1-indexed), opcional.</param>
  /// <param name="pageSize">Quantidade de dias por página (1..365), opcional.</param>
  /// <param name="statusFilter">Filtro opcional: <c>todos</c>, <c>pendentes</c> ou <c>concluidos</c>.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com os dias filtrados/paginados ou erro previsível.</returns>
  public async Task<Result<BibleChallengeSchedulePageDto>> ExecuteAsync(
    Guid userId,
    int? page = null,
    int? pageSize = null,
    string? statusFilter = null,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<BibleChallengeSchedulePageDto>(BibleErrors.InvalidUserId);
    }

    if (page.HasValue && page.Value < 1)
    {
      return Result.Failure<BibleChallengeSchedulePageDto>(InvalidSchedulePagination);
    }

    if (pageSize.HasValue && pageSize.Value is < 1 or > BibleModule.DefaultPlanDays)
    {
      return Result.Failure<BibleChallengeSchedulePageDto>(InvalidSchedulePagination);
    }

    var normalizedFilter = string.IsNullOrWhiteSpace(statusFilter)
      ? "todos"
      : statusFilter.Trim().ToLowerInvariant();

    if (normalizedFilter is not ("todos" or "pendentes" or "concluidos"))
    {
      return Result.Failure<BibleChallengeSchedulePageDto>(InvalidScheduleStatusFilter);
    }

    var activeCycle = await challengeRepository.GetActiveCycleByUserIdAsync(userId, cancellationToken);
    if (activeCycle is null)
    {
      return Result.Failure<BibleChallengeSchedulePageDto>(BibleErrors.ActiveCycleNotFound);
    }

    var catalog = await textRepository.GetChapterCatalogAsync(cancellationToken);
    var catalogByIndex = catalog.ToDictionary(c => c.CanonicalIndex);
    var completionDateByIndex = activeCycle.Completions.ToDictionary(
      c => c.CanonicalChapterIndex,
      c => c.CompletedOnDate);

    var allDays = activeCycle.ScheduleDays
      .Select(d => BibleChallengeSnapshotBuilder.ToScheduleDayDto(d, catalogByIndex, completionDateByIndex))
      .ToList();

    var filteredDays = normalizedFilter switch
    {
      "pendentes" => allDays.Where(static d => !d.IsCompleted).ToList(),
      "concluidos" => allDays.Where(static d => d.IsCompleted).ToList(),
      _ => allDays
    };

    var totalDays = filteredDays.Count;
    var effectivePage = page ?? 1;
    var effectivePageSize = pageSize ?? (totalDays > 0 ? totalDays : BibleModule.DefaultPlanDays);

    var pagedDays = page.HasValue || pageSize.HasValue
      ? filteredDays.Skip((effectivePage - 1) * effectivePageSize).Take(effectivePageSize).ToArray()
      : filteredDays.ToArray();

    return Result.Success(
      new BibleChallengeSchedulePageDto(
        CycleId: activeCycle.Id,
        ScheduleVersion: activeCycle.CurrentScheduleVersion,
        TotalDays: totalDays,
        Page: effectivePage,
        PageSize: effectivePageSize,
        StatusFilter: normalizedFilter,
        Days: Array.AsReadOnly(pagedDays)));
  }
}
