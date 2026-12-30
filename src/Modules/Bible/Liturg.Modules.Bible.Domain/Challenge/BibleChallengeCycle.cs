using Liturg.SharedKernel;

namespace Liturg.Modules.Bible.Domain;

/// <summary>
/// Agregado raiz que governa um ciclo do Desafio de Leitura da Bíblia em 1 Ano de um usuário autenticado (ADR-0053).
/// Garante as invariantes de progresso por capítulo, conclusão automática no 1.301º capítulo, recálculo por compressão e arquivamento.
/// </summary>
public sealed class BibleChallengeCycle
{
  private readonly List<BibleChallengeScheduleDay> _scheduleDays;
  private readonly Dictionary<int, BibleChapterCompletion> _completions;

  private BibleChallengeCycle(
    Guid id,
    Guid userId,
    BibleChallengeStatus status,
    DateOnly startDate,
    DateOnly targetEndDate,
    int currentScheduleVersion,
    int recalculationCount,
    DateTimeOffset startedAtUtc,
    DateTimeOffset? completedAtUtc,
    DateTimeOffset? archivedAtUtc,
    DateTimeOffset updatedAtUtc,
    byte[]? rowVersion,
    IEnumerable<BibleChallengeScheduleDay> scheduleDays,
    IEnumerable<BibleChapterCompletion> completions)
  {
    Id = id;
    UserId = userId;
    Status = status;
    StartDate = startDate;
    TargetEndDate = targetEndDate;
    CurrentScheduleVersion = currentScheduleVersion;
    RecalculationCount = recalculationCount;
    StartedAtUtc = startedAtUtc;
    CompletedAtUtc = completedAtUtc;
    ArchivedAtUtc = archivedAtUtc;
    UpdatedAtUtc = updatedAtUtc;
    RowVersion = rowVersion is null ? null : rowVersion.ToArray();
    _scheduleDays = scheduleDays.OrderBy(d => d.DayNumber).ToList();
    _completions = completions.ToDictionary(c => c.CanonicalChapterIndex);
  }

  /// <summary>
  /// Identificador único do ciclo.
  /// </summary>
  public Guid Id { get; }

  /// <summary>
  /// Identificador lógico do usuário autenticado proprietário do ciclo.
  /// </summary>
  public Guid UserId { get; }

  /// <summary>
  /// Status atual do ciclo (<see cref="BibleChallengeStatus.Active"/>, <see cref="BibleChallengeStatus.Completed"/> ou <see cref="BibleChallengeStatus.Archived"/>).
  /// </summary>
  public BibleChallengeStatus Status { get; private set; }

  /// <summary>
  /// Data de início configurada para o ciclo.
  /// </summary>
  public DateOnly StartDate { get; }

  /// <summary>
  /// Data final prevista para conclusão do ciclo (inicialmente <c>StartDate + 364 dias</c>).
  /// </summary>
  public DateOnly TargetEndDate { get; private set; }

  /// <summary>
  /// Versão incremental do cronograma do ciclo (inicia em 1 e aumenta a cada recálculo aplicado).
  /// </summary>
  public int CurrentScheduleVersion { get; private set; }

  /// <summary>
  /// Quantidade de recálculos de ritmo aplicados neste ciclo.
  /// </summary>
  public int RecalculationCount { get; private set; }

  /// <summary>
  /// Instante UTC em que o ciclo foi iniciado.
  /// </summary>
  public DateTimeOffset StartedAtUtc { get; }

  /// <summary>
  /// Instante UTC em que o ciclo foi concluído automaticamente no 1.301º capítulo, quando aplicável.
  /// </summary>
  public DateTimeOffset? CompletedAtUtc { get; private set; }

  /// <summary>
  /// Instante UTC em que o ciclo foi arquivado, quando aplicável.
  /// </summary>
  public DateTimeOffset? ArchivedAtUtc { get; private set; }

  /// <summary>
  /// Instante UTC da última alteração registrada no ciclo.
  /// </summary>
  public DateTimeOffset UpdatedAtUtc { get; private set; }

  /// <summary>
  /// Token opaco de concorrência otimista gerenciado pela persistência (<c>rowversion</c> no SQL Server).
  /// </summary>
  public byte[]? RowVersion { get; }

  /// <summary>
  /// Dias do cronograma atual do ciclo ordenados por <see cref="BibleChallengeScheduleDay.DayNumber"/>.
  /// </summary>
  public IReadOnlyList<BibleChallengeScheduleDay> ScheduleDays => _scheduleDays.AsReadOnly();

  /// <summary>
  /// Conclusões individuais de capítulos registradas neste ciclo.
  /// </summary>
  public IReadOnlyCollection<BibleChapterCompletion> Completions => _completions.Values;

  /// <summary>
  /// Inicia um novo ciclo ativo do Desafio da Bíblia em 1 Ano distribuindo os 1.301 capítulos em 365 dias.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="startDate">Data de início desejada pelo usuário.</param>
  /// <param name="allChapterWeights">Pesos em versículos de todos os 1.301 capítulos em ordem canônica.</param>
  /// <param name="nowUtc">Instante UTC atual.</param>
  /// <param name="cycleId">Identificador opcional do ciclo (gera um novo <see cref="Guid"/> quando omitido).</param>
  /// <returns><see cref="Result{T}"/> contendo o novo ciclo ativo ou erro de validação.</returns>
  public static Result<BibleChallengeCycle> Start(
    Guid userId,
    DateOnly startDate,
    IReadOnlyList<BibleChapterWeight>? allChapterWeights,
    DateTimeOffset nowUtc,
    Guid? cycleId = null)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<BibleChallengeCycle>(BibleErrors.InvalidUserId);
    }

    if (allChapterWeights is null || allChapterWeights.Count != BibleModule.ExpectedChapterCount)
    {
      return Result.Failure<BibleChallengeCycle>(BibleErrors.BibleCatalogNotIngested);
    }

    var orderedWeights = allChapterWeights
      .OrderBy(w => w.CanonicalIndex)
      .ToArray();

    var planResult = BibleReadingPlanScheduler.Schedule(orderedWeights, BibleModule.DefaultPlanDays);
    if (planResult.IsFailure)
    {
      return Result.Failure<BibleChallengeCycle>(planResult.Error);
    }

    var resolvedCycleId = cycleId ?? Guid.NewGuid();
    if (resolvedCycleId == Guid.Empty)
    {
      resolvedCycleId = Guid.NewGuid();
    }

    var scheduleDays = new List<BibleChallengeScheduleDay>(planResult.Value.Days.Count);
    foreach (var scheduledDay in planResult.Value.Days)
    {
      var dayResult = BibleChallengeScheduleDay.Create(
        resolvedCycleId,
        scheduledDay.DayNumber,
        startDate.AddDays(scheduledDay.DayNumber - 1),
        scheduledDay.CanonicalChapterIndices,
        scheduledDay.TotalVerses);

      if (dayResult.IsFailure)
      {
        return Result.Failure<BibleChallengeCycle>(dayResult.Error);
      }

      scheduleDays.Add(dayResult.Value);
    }

    var targetEndDate = startDate.AddDays(BibleModule.DefaultPlanDays - 1);

    return Result.Success(
      new BibleChallengeCycle(
        id: resolvedCycleId,
        userId: userId,
        status: BibleChallengeStatus.Active,
        startDate: startDate,
        targetEndDate: targetEndDate,
        currentScheduleVersion: 1,
        recalculationCount: 0,
        startedAtUtc: nowUtc,
        completedAtUtc: null,
        archivedAtUtc: null,
        updatedAtUtc: nowUtc,
        rowVersion: null,
        scheduleDays: scheduleDays,
        completions: []));
  }

  /// <summary>
  /// Reidrata um agregado <see cref="BibleChallengeCycle"/> a partir dos dados carregados do banco de dados.
  /// </summary>
  public static BibleChallengeCycle Rehydrate(
    Guid id,
    Guid userId,
    BibleChallengeStatus status,
    DateOnly startDate,
    DateOnly targetEndDate,
    int currentScheduleVersion,
    int recalculationCount,
    DateTimeOffset startedAtUtc,
    DateTimeOffset? completedAtUtc,
    DateTimeOffset? archivedAtUtc,
    DateTimeOffset updatedAtUtc,
    byte[]? rowVersion,
    IReadOnlyList<BibleChallengeScheduleDay> scheduleDays,
    IReadOnlyList<BibleChapterCompletion> completions) =>
    new(
      id,
      userId,
      status,
      startDate,
      targetEndDate,
      currentScheduleVersion,
      recalculationCount,
      startedAtUtc,
      completedAtUtc,
      archivedAtUtc,
      updatedAtUtc,
      rowVersion,
      scheduleDays,
      completions);

  /// <summary>
  /// Indica se um capítulo específico já foi concluído neste ciclo.
  /// </summary>
  /// <param name="canonicalChapterIndex">Índice canônico global do capítulo (1 a 1.301).</param>
  /// <returns><c>true</c> se o capítulo já foi marcado como concluído.</returns>
  public bool IsChapterCompleted(int canonicalChapterIndex) =>
    _completions.ContainsKey(canonicalChapterIndex);

  /// <summary>
  /// Marca ou desmarca a conclusão de um capítulo individual de forma idempotente, concluindo o ciclo
  /// automaticamente ao atingir os 1.301 capítulos canônicos.
  /// </summary>
  /// <param name="canonicalChapterIndex">Índice canônico global do capítulo (1 a 1.301).</param>
  /// <param name="isCompleted"><c>true</c> para marcar como concluído; <c>false</c> para desmarcar.</param>
  /// <param name="completedOnDate">Data local de referência da leitura.</param>
  /// <param name="nowUtc">Instante UTC atual.</param>
  /// <returns><see cref="Result{T}"/> com detalhes da mutação ou erro de domínio.</returns>
  public Result<ChapterCompletionMutationResult> SetChapterCompletion(
    int canonicalChapterIndex,
    bool isCompleted,
    DateOnly completedOnDate,
    DateTimeOffset nowUtc)
  {
    if (Status != BibleChallengeStatus.Active)
    {
      return Result.Failure<ChapterCompletionMutationResult>(BibleErrors.ChallengeNotActive);
    }

    if (canonicalChapterIndex is < 1 or > BibleModule.ExpectedChapterCount)
    {
      return Result.Failure<ChapterCompletionMutationResult>(BibleErrors.InvalidCanonicalChapterIndex);
    }

    var affectedDay = FindScheduleDayContaining(canonicalChapterIndex);
    var completedBefore = GetCompletedChapterSet();
    var wasDayCompletedBefore = affectedDay is not null && affectedDay.IsCompletedBy(completedBefore);

    var wasAlreadyInRequestedState = false;
    if (isCompleted)
    {
      if (_completions.ContainsKey(canonicalChapterIndex))
      {
        wasAlreadyInRequestedState = true;
      }
      else
      {
        var completionResult = BibleChapterCompletion.Create(
          Id,
          canonicalChapterIndex,
          completedOnDate,
          nowUtc);

        if (completionResult.IsFailure)
        {
          return Result.Failure<ChapterCompletionMutationResult>(completionResult.Error);
        }

        _completions[canonicalChapterIndex] = completionResult.Value;
      }
    }
    else
    {
      if (!_completions.Remove(canonicalChapterIndex))
      {
        wasAlreadyInRequestedState = true;
      }
    }

    var completedAfter = GetCompletedChapterSet();
    var affectedDayIsCompleted = affectedDay is not null && affectedDay.IsCompletedBy(completedAfter);
    var affectedDayCompletedNow = affectedDay is not null && !wasDayCompletedBefore && affectedDayIsCompleted;

    var cycleCompletedNow = false;
    if (_completions.Count >= BibleModule.ExpectedChapterCount && Status == BibleChallengeStatus.Active)
    {
      Status = BibleChallengeStatus.Completed;
      CompletedAtUtc = nowUtc;
      cycleCompletedNow = true;
    }

    if (!wasAlreadyInRequestedState || cycleCompletedNow)
    {
      UpdatedAtUtc = nowUtc;
    }

    return Result.Success(
      new ChapterCompletionMutationResult(
        CanonicalChapterIndex: canonicalChapterIndex,
        IsCompleted: isCompleted,
        WasAlreadyInRequestedState: wasAlreadyInRequestedState,
        AffectedDayNumber: affectedDay?.DayNumber,
        AffectedDayCompletedNow: affectedDayCompletedNow,
        AffectedDayIsCompleted: affectedDayIsCompleted,
        CycleCompletedNow: cycleCompletedNow,
        CycleStatus: Status));
  }

  /// <summary>
  /// Conclui em uma única operação todos os capítulos pendentes de um dia do cronograma atual.
  /// </summary>
  /// <param name="dayNumber">Número do dia no cronograma atual (<c>&gt;= 1</c>).</param>
  /// <param name="completedOnDate">Data local de referência da leitura.</param>
  /// <param name="nowUtc">Instante UTC atual.</param>
  /// <returns><see cref="Result{T}"/> com os capítulos recém-concluídos ou erro de domínio.</returns>
  public Result<DayCompletionMutationResult> CompleteDay(
    int dayNumber,
    DateOnly completedOnDate,
    DateTimeOffset nowUtc)
  {
    if (Status != BibleChallengeStatus.Active)
    {
      return Result.Failure<DayCompletionMutationResult>(BibleErrors.ChallengeNotActive);
    }

    if (dayNumber <= 0)
    {
      return Result.Failure<DayCompletionMutationResult>(BibleErrors.InvalidDayNumber);
    }

    var day = _scheduleDays.FirstOrDefault(d => d.DayNumber == dayNumber);
    if (day is null)
    {
      return Result.Failure<DayCompletionMutationResult>(BibleErrors.ScheduleDayNotFound);
    }

    var wasAlreadyCompleted = day.IsCompletedBy(GetCompletedChapterSet());
    var newlyCompleted = new List<int>(day.CanonicalChapterIndices.Count);

    foreach (var chapterIndex in day.CanonicalChapterIndices)
    {
      if (_completions.ContainsKey(chapterIndex))
      {
        continue;
      }

      var completionResult = BibleChapterCompletion.Create(
        Id,
        chapterIndex,
        completedOnDate,
        nowUtc);

      if (completionResult.IsFailure)
      {
        return Result.Failure<DayCompletionMutationResult>(completionResult.Error);
      }

      _completions[chapterIndex] = completionResult.Value;
      newlyCompleted.Add(chapterIndex);
    }

    var cycleCompletedNow = false;
    if (_completions.Count >= BibleModule.ExpectedChapterCount && Status == BibleChallengeStatus.Active)
    {
      Status = BibleChallengeStatus.Completed;
      CompletedAtUtc = nowUtc;
      cycleCompletedNow = true;
    }

    if (newlyCompleted.Count > 0 || cycleCompletedNow)
    {
      UpdatedAtUtc = nowUtc;
    }

    return Result.Success(
      new DayCompletionMutationResult(
        DayNumber: dayNumber,
        NewlyCompletedChapterIndices: Array.AsReadOnly(newlyCompleted.ToArray()),
        DayCompletedNow: !wasAlreadyCompleted && day.IsCompletedBy(GetCompletedChapterSet()),
        CycleCompletedNow: cycleCompletedNow,
        CycleStatus: Status));
  }

  /// <summary>
  /// Calcula a prévia do recálculo de ritmo por compressão sem mutar o estado do ciclo.
  /// </summary>
  /// <param name="today">Data de referência local a partir da qual os capítulos pendentes serão redistribuídos.</param>
  /// <param name="newTargetEndDate">Nova data final opcional (obrigatória quando <paramref name="today"/> ultrapassou <see cref="TargetEndDate"/>).</param>
  /// <param name="allChapterWeights">Pesos em versículos de todos os capítulos canônicos.</param>
  /// <returns><see cref="Result{T}"/> com a prévia calculada ou falha (ex.: <c>BibleChallenge.DeadlineExpired</c>).</returns>
  public Result<BibleChallengeRecalculationPreview> PreviewRecalculation(
    DateOnly today,
    DateOnly? newTargetEndDate,
    IReadOnlyList<BibleChapterWeight>? allChapterWeights) =>
    BuildRecalculationPreview(today, newTargetEndDate, allChapterWeights);

  /// <summary>
  /// Aplica o recálculo de ritmo por compressão, preservando os dias já concluídos e redistribuindo os capítulos
  /// pendentes em ordem canônica estrita pelos dias restantes até a data final efetiva (ADR-0053).
  /// </summary>
  /// <param name="today">Data de referência local a partir da qual os capítulos pendentes serão redistribuídos.</param>
  /// <param name="newTargetEndDate">Nova data final opcional (obrigatória quando o prazo original já venceu).</param>
  /// <param name="allChapterWeights">Pesos em versículos de todos os capítulos canônicos.</param>
  /// <param name="nowUtc">Instante UTC atual.</param>
  /// <returns><see cref="Result{T}"/> com o resumo do novo cronograma aplicado ou falha de domínio.</returns>
  public Result<BibleChallengeRecalculationPreview> RecalculatePace(
    DateOnly today,
    DateOnly? newTargetEndDate,
    IReadOnlyList<BibleChapterWeight>? allChapterWeights,
    DateTimeOffset nowUtc)
  {
    var previewResult = BuildRecalculationPreview(today, newTargetEndDate, allChapterWeights);
    if (previewResult.IsFailure)
    {
      return previewResult;
    }

    var preview = previewResult.Value;

    _scheduleDays.Clear();
    _scheduleDays.AddRange(preview.ProposedSchedule);
    TargetEndDate = preview.EffectiveTargetEndDate;
    CurrentScheduleVersion++;
    RecalculationCount++;
    UpdatedAtUtc = nowUtc;

    return Result.Success(preview);
  }

  /// <summary>
  /// Arquiva o ciclo ativo para permitir o início de um novo ciclo preservando o histórico da conta.
  /// </summary>
  /// <param name="nowUtc">Instante UTC do arquivamento.</param>
  /// <returns><see cref="Result"/> indicando sucesso ou conflito caso o ciclo não esteja ativo.</returns>
  public Result Archive(DateTimeOffset nowUtc)
  {
    if (Status != BibleChallengeStatus.Active)
    {
      return Result.Failure(BibleErrors.ChallengeNotActive);
    }

    Status = BibleChallengeStatus.Archived;
    ArchivedAtUtc = nowUtc;
    UpdatedAtUtc = nowUtc;
    return Result.Success();
  }

  /// <summary>
  /// Calcula o conjunto de métricas derivadas deste ciclo na data de referência informada.
  /// </summary>
  /// <param name="today">Data local de referência para avaliação de ritmo e sequência.</param>
  /// <param name="books">Lista dos 73 livros canônicos da Bíblia Católica.</param>
  /// <param name="chapterCatalog">Catálogo leve dos 1.301 capítulos canônicos.</param>
  /// <returns>Métricas completas do ciclo.</returns>
  public BibleChallengeMetrics CalculateMetrics(
    DateOnly today,
    IReadOnlyList<BibleBook> books,
    IReadOnlyList<BibleChapterCatalogEntry> chapterCatalog) =>
    BibleChallengeMetricsCalculator.Calculate(this, today, books, chapterCatalog);

  private Result<BibleChallengeRecalculationPreview> BuildRecalculationPreview(
    DateOnly today,
    DateOnly? newTargetEndDate,
    IReadOnlyList<BibleChapterWeight>? allChapterWeights)
  {
    if (Status != BibleChallengeStatus.Active)
    {
      return Result.Failure<BibleChallengeRecalculationPreview>(BibleErrors.ChallengeNotActive);
    }

    if (allChapterWeights is null || allChapterWeights.Count == 0)
    {
      return Result.Failure<BibleChallengeRecalculationPreview>(BibleErrors.BibleCatalogNotIngested);
    }

    // Seleciona estritamente os capítulos ainda não concluídos em ordem canônica crescente,
    // lidando corretamente com leituras feitas fora de ordem antes da compressão.
    var remainingWeights = allChapterWeights
      .Where(w => !_completions.ContainsKey(w.CanonicalIndex))
      .OrderBy(w => w.CanonicalIndex)
      .ToArray();

    if (remainingWeights.Length == 0)
    {
      return Result.Failure<BibleChallengeRecalculationPreview>(BibleErrors.NoRemainingChaptersToRecalculate);
    }

    if (today > TargetEndDate && !newTargetEndDate.HasValue)
    {
      return Result.Failure<BibleChallengeRecalculationPreview>(BibleErrors.DeadlineExpired);
    }

    if (newTargetEndDate.HasValue && newTargetEndDate.Value < today)
    {
      return Result.Failure<BibleChallengeRecalculationPreview>(BibleErrors.InvalidTargetEndDate);
    }

    var effectiveTargetEndDate = newTargetEndDate ?? TargetEndDate;
    var availableDays = effectiveTargetEndDate.DayNumber - today.DayNumber + 1;

    var planResult = BibleReadingPlanScheduler.Schedule(remainingWeights, availableDays);
    if (planResult.IsFailure)
    {
      return Result.Failure<BibleChallengeRecalculationPreview>(planResult.Error);
    }

    var completedSet = GetCompletedChapterSet();
    var preservedCompletedDays = _scheduleDays
      .Where(d => d.IsCompletedBy(completedSet))
      .OrderBy(d => d.ScheduledDate)
      .ThenBy(d => d.DayNumber)
      .ToList();

    var proposedSchedule = new List<BibleChallengeScheduleDay>(
      preservedCompletedDays.Count + planResult.Value.Days.Count);

    var nextDayNumber = 1;
    foreach (var completedDay in preservedCompletedDays)
    {
      proposedSchedule.Add(completedDay.WithDayNumber(nextDayNumber++));
    }

    for (var i = 0; i < planResult.Value.Days.Count; i++)
    {
      var scheduledDay = planResult.Value.Days[i];
      var dayResult = BibleChallengeScheduleDay.Create(
        Id,
        nextDayNumber++,
        today.AddDays(i),
        scheduledDay.CanonicalChapterIndices,
        scheduledDay.TotalVerses);

      if (dayResult.IsFailure)
      {
        return Result.Failure<BibleChallengeRecalculationPreview>(dayResult.Error);
      }

      proposedSchedule.Add(dayResult.Value);
    }

    var newPendingDaysCount = planResult.Value.Days.Count;
    var averageChaptersPerDay = Math.Round(remainingWeights.Length / (double)newPendingDaysCount, 2);
    var averageVersesPerDay = Math.Round(planResult.Value.TargetVersesPerDay, 2);

    return Result.Success(
      new BibleChallengeRecalculationPreview(
        ReferenceDate: today,
        EffectiveTargetEndDate: effectiveTargetEndDate,
        RemainingChapters: remainingWeights.Length,
        RemainingDays: newPendingDaysCount,
        AverageChaptersPerDay: averageChaptersPerDay,
        AverageVersesPerDay: averageVersesPerDay,
        PreservedCompletedDaysCount: preservedCompletedDays.Count,
        NewPendingDaysCount: newPendingDaysCount,
        TargetEndDateChanged: effectiveTargetEndDate != TargetEndDate,
        ProposedSchedule: Array.AsReadOnly(proposedSchedule.ToArray())));
  }

  private BibleChallengeScheduleDay? FindScheduleDayContaining(int canonicalChapterIndex)
  {
    for (var i = 0; i < _scheduleDays.Count; i++)
    {
      if (_scheduleDays[i].ContainsChapter(canonicalChapterIndex))
      {
        return _scheduleDays[i];
      }
    }

    return null;
  }

  private HashSet<int> GetCompletedChapterSet() => _completions.Keys.ToHashSet();
}
