using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Bible;

/// <summary>
/// Testes unitários das regras de domínio e transições do agregado <see cref="BibleChallengeCycle"/>.
/// </summary>
public sealed class BibleChallengeCycleTests
{
  private static readonly DateTimeOffset FixedNowUtc = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);

  private static IReadOnlyList<BibleChapterWeight> CreateCanonicalWeights()
  {
    var weights = new BibleChapterWeight[BibleModule.ExpectedChapterCount];
    for (var i = 1; i <= BibleModule.ExpectedChapterCount; i++)
    {
      // Variação realista de versículos (incluindo capítulo longo análogo ao Salmo 119).
      var verses = i == 600 ? 176 : 18 + (i % 25);
      weights[i - 1] = new BibleChapterWeight(i, verses);
    }

    return weights;
  }

  /// <summary>
  /// Garante que <see cref="BibleChallengeCycle.Start"/> cria um ciclo ativo de 365 dias distribuindo
  /// exatamente os 1.301 capítulos em ordem canônica com <c>TargetEndDate = StartDate + 364</c>.
  /// </summary>
  [Fact]
  public void Start_creates_active_365_day_cycle_covering_all_1301_chapters()
  {
    var userId = Guid.NewGuid();
    var startDate = new DateOnly(2026, 1, 10);
    var weights = CreateCanonicalWeights();

    var result = BibleChallengeCycle.Start(userId, startDate, weights, FixedNowUtc);

    Assert.True(result.IsSuccess);
    var cycle = result.Value;
    Assert.Equal(userId, cycle.UserId);
    Assert.Equal(BibleChallengeStatus.Active, cycle.Status);
    Assert.Equal(startDate, cycle.StartDate);
    Assert.Equal(startDate.AddDays(364), cycle.TargetEndDate);
    Assert.Equal(1, cycle.CurrentScheduleVersion);
    Assert.Equal(0, cycle.RecalculationCount);
    Assert.Equal(365, cycle.ScheduleDays.Count);
    Assert.Empty(cycle.Completions);

    var flattened = cycle.ScheduleDays.SelectMany(d => d.CanonicalChapterIndices).ToArray();
    Assert.Equal(BibleModule.ExpectedChapterCount, flattened.Length);
    Assert.Equal(Enumerable.Range(1, BibleModule.ExpectedChapterCount), flattened);
    Assert.Equal(startDate, cycle.ScheduleDays[0].ScheduledDate);
    Assert.Equal(startDate.AddDays(364), cycle.ScheduleDays[^1].ScheduledDate);
  }

  /// <summary>
  /// Garante que <see cref="BibleChallengeCycle.Start"/> falha para usuário vazio ou catálogo incompleto.
  /// </summary>
  [Fact]
  public void Start_fails_for_empty_user_or_incomplete_catalog()
  {
    var weights = CreateCanonicalWeights();

    var emptyUser = BibleChallengeCycle.Start(Guid.Empty, new DateOnly(2026, 1, 1), weights, FixedNowUtc);
    Assert.True(emptyUser.IsFailure);
    Assert.Equal(BibleErrors.InvalidUserId.Code, emptyUser.Error.Code);
    Assert.Equal(ErrorType.Validation, emptyUser.Error.ErrorType);

    var incomplete = BibleChallengeCycle.Start(
      Guid.NewGuid(),
      new DateOnly(2026, 1, 1),
      weights.Take(100).ToArray(),
      FixedNowUtc);
    Assert.True(incomplete.IsFailure);
    Assert.Equal(BibleErrors.BibleCatalogNotIngested.Code, incomplete.Error.Code);
    Assert.Equal(ErrorType.Conflict, incomplete.Error.ErrorType);
  }

  /// <summary>
  /// Garante que <see cref="BibleChallengeCycle.SetChapterCompletion"/> é idempotente ao marcar e desmarcar,
  /// sinalizando <c>AffectedDayCompletedNow</c> apenas no capítulo que completa o dia.
  /// </summary>
  [Fact]
  public void SetChapterCompletion_is_idempotent_and_detects_day_completion()
  {
    var startDate = new DateOnly(2026, 3, 1);
    var cycle = BibleChallengeCycle.Start(Guid.NewGuid(), startDate, CreateCanonicalWeights(), FixedNowUtc).Value;
    var day1 = cycle.ScheduleDays[0];
    Assert.True(day1.CanonicalChapterIndices.Count >= 2);

    // Marca todos os capítulos do dia 1 exceto o último.
    for (var i = 0; i < day1.CanonicalChapterIndices.Count - 1; i++)
    {
      var res = cycle.SetChapterCompletion(day1.CanonicalChapterIndices[i], true, startDate, FixedNowUtc);
      Assert.True(res.IsSuccess);
      Assert.False(res.Value.WasAlreadyInRequestedState);
      Assert.Equal(1, res.Value.AffectedDayNumber);
      Assert.False(res.Value.AffectedDayCompletedNow);
      Assert.False(res.Value.AffectedDayIsCompleted);
    }

    // Marca o último capítulo do dia 1 -> dia 1 concluído exatamente agora.
    var lastChapter = day1.CanonicalChapterIndices[^1];
    var completeDayResult = cycle.SetChapterCompletion(lastChapter, true, startDate, FixedNowUtc);
    Assert.True(completeDayResult.IsSuccess);
    Assert.False(completeDayResult.Value.WasAlreadyInRequestedState);
    Assert.True(completeDayResult.Value.AffectedDayCompletedNow);
    Assert.True(completeDayResult.Value.AffectedDayIsCompleted);

    // Repetir a marcação do mesmo capítulo é idempotente e não dispara nova conclusão do dia.
    var idempotentMark = cycle.SetChapterCompletion(lastChapter, true, startDate, FixedNowUtc.AddMinutes(5));
    Assert.True(idempotentMark.IsSuccess);
    Assert.True(idempotentMark.Value.WasAlreadyInRequestedState);
    Assert.False(idempotentMark.Value.AffectedDayCompletedNow);
    Assert.True(idempotentMark.Value.AffectedDayIsCompleted);

    // Desmarcar o capítulo remove a conclusão do dia; desmarcar novamente é idempotente.
    var unmark = cycle.SetChapterCompletion(lastChapter, false, startDate, FixedNowUtc.AddMinutes(10));
    Assert.True(unmark.IsSuccess);
    Assert.False(unmark.Value.WasAlreadyInRequestedState);
    Assert.False(unmark.Value.AffectedDayIsCompleted);

    var idempotentUnmark = cycle.SetChapterCompletion(lastChapter, false, startDate, FixedNowUtc.AddMinutes(12));
    Assert.True(idempotentUnmark.IsSuccess);
    Assert.True(idempotentUnmark.Value.WasAlreadyInRequestedState);
  }

  /// <summary>
  /// Garante que <see cref="BibleChallengeCycle.CompleteDay"/> conclui todos os capítulos pendentes de um dia,
  /// é idempotente na repetição e distingue <c>InvalidDayNumber</c> (400) de <c>ScheduleDayNotFound</c> (404).
  /// </summary>
  [Fact]
  public void CompleteDay_completes_pending_chapters_and_validates_day_number()
  {
    var startDate = new DateOnly(2026, 3, 1);
    var cycle = BibleChallengeCycle.Start(Guid.NewGuid(), startDate, CreateCanonicalWeights(), FixedNowUtc).Value;
    var day1 = cycle.ScheduleDays[0];

    var invalidDay = cycle.CompleteDay(0, startDate, FixedNowUtc);
    Assert.True(invalidDay.IsFailure);
    Assert.Equal(BibleErrors.InvalidDayNumber.Code, invalidDay.Error.Code);
    Assert.Equal(ErrorType.Validation, invalidDay.Error.ErrorType);

    var notFoundDay = cycle.CompleteDay(999, startDate, FixedNowUtc);
    Assert.True(notFoundDay.IsFailure);
    Assert.Equal(BibleErrors.ScheduleDayNotFound.Code, notFoundDay.Error.Code);
    Assert.Equal(ErrorType.NotFound, notFoundDay.Error.ErrorType);

    // Conclui 1 capítulo antes de chamar CompleteDay.
    var firstChapter = day1.CanonicalChapterIndices[0];
    Assert.True(cycle.SetChapterCompletion(firstChapter, true, startDate, FixedNowUtc).IsSuccess);

    var completeRes = cycle.CompleteDay(1, startDate, FixedNowUtc.AddMinutes(1));
    Assert.True(completeRes.IsSuccess);
    Assert.True(completeRes.Value.DayCompletedNow);
    Assert.Equal(day1.CanonicalChapterIndices.Count - 1, completeRes.Value.NewlyCompletedChapterIndices.Count);
    Assert.DoesNotContain(firstChapter, completeRes.Value.NewlyCompletedChapterIndices);

    // Repetição é idempotente.
    var repeatRes = cycle.CompleteDay(1, startDate, FixedNowUtc.AddMinutes(2));
    Assert.True(repeatRes.IsSuccess);
    Assert.False(repeatRes.Value.DayCompletedNow);
    Assert.Empty(repeatRes.Value.NewlyCompletedChapterIndices);
  }

  /// <summary>
  /// Garante que o ciclo transiciona automaticamente para <see cref="BibleChallengeStatus.Completed"/>
  /// ao concluir o 1.301º capítulo e bloqueia novas mutações posteriormente.
  /// </summary>
  [Fact]
  public void Completing_1301st_chapter_automatically_completes_cycle_and_blocks_further_mutations()
  {
    var startDate = new DateOnly(2026, 1, 1);
    var weights = CreateCanonicalWeights();
    var cycle = BibleChallengeCycle.Start(Guid.NewGuid(), startDate, weights, FixedNowUtc).Value;

    for (var idx = 1; idx < BibleModule.ExpectedChapterCount; idx++)
    {
      var res = cycle.SetChapterCompletion(idx, true, startDate, FixedNowUtc);
      Assert.True(res.IsSuccess);
      Assert.False(res.Value.CycleCompletedNow);
      Assert.Equal(BibleChallengeStatus.Active, cycle.Status);
    }

    var finalTime = FixedNowUtc.AddDays(300);
    var finalRes = cycle.SetChapterCompletion(BibleModule.ExpectedChapterCount, true, startDate.AddDays(300), finalTime);

    Assert.True(finalRes.IsSuccess);
    Assert.True(finalRes.Value.CycleCompletedNow);
    Assert.Equal(BibleChallengeStatus.Completed, finalRes.Value.CycleStatus);
    Assert.Equal(BibleChallengeStatus.Completed, cycle.Status);
    Assert.Equal(finalTime, cycle.CompletedAtUtc);

    // Qualquer nova mutação após conclusão deve falhar com BibleChallenge.NotActive.
    var postMutation = cycle.SetChapterCompletion(1, false, startDate.AddDays(301), finalTime.AddHours(1));
    Assert.True(postMutation.IsFailure);
    Assert.Equal(BibleErrors.ChallengeNotActive.Code, postMutation.Error.Code);

    var postArchive = cycle.Archive(finalTime.AddHours(1));
    Assert.True(postArchive.IsFailure);
    Assert.Equal(BibleErrors.ChallengeNotActive.Code, postArchive.Error.Code);
  }

  /// <summary>
  /// Garante que o recálculo por compressão preserva dias já concluídos, redistribui capítulos pendentes
  /// em ordem canônica mesmo após leituras fora de ordem e não muta o ciclo no modo <c>PreviewRecalculation</c>.
  /// </summary>
  [Fact]
  public void RecalculatePace_preserves_completed_days_and_handles_out_of_order_readings()
  {
    var startDate = new DateOnly(2026, 1, 1);
    var weights = CreateCanonicalWeights();
    var cycle = BibleChallengeCycle.Start(Guid.NewGuid(), startDate, weights, FixedNowUtc).Value;

    // Conclui integralmente o Dia 1 e lê capítulos fora de ordem (ex.: 500, 1000, 1301).
    Assert.True(cycle.CompleteDay(1, startDate, FixedNowUtc).IsSuccess);
    Assert.True(cycle.SetChapterCompletion(500, true, startDate.AddDays(2), FixedNowUtc).IsSuccess);
    Assert.True(cycle.SetChapterCompletion(1000, true, startDate.AddDays(2), FixedNowUtc).IsSuccess);
    Assert.True(cycle.SetChapterCompletion(1301, true, startDate.AddDays(2), FixedNowUtc).IsSuccess);

    var today = startDate.AddDays(60);
    var previewResult = cycle.PreviewRecalculation(today, null, weights);

    Assert.True(previewResult.IsSuccess);
    // Preview não altera versão nem contador.
    Assert.Equal(1, cycle.CurrentScheduleVersion);
    Assert.Equal(0, cycle.RecalculationCount);

    var applyTime = FixedNowUtc.AddDays(60);
    var applyResult = cycle.RecalculatePace(today, null, weights, applyTime);

    Assert.True(applyResult.IsSuccess);
    Assert.Equal(2, cycle.CurrentScheduleVersion);
    Assert.Equal(1, cycle.RecalculationCount);
    Assert.Equal(1, applyResult.Value.PreservedCompletedDaysCount);
    Assert.False(applyResult.Value.TargetEndDateChanged);

    // Dia 1 preservado com data original.
    Assert.Equal(startDate, cycle.ScheduleDays[0].ScheduledDate);
    Assert.Equal(1, cycle.ScheduleDays[0].DayNumber);

    // Dias pendentes começam exatamente em today e não contêm nenhum capítulo já concluído.
    var newPendingDays = cycle.ScheduleDays.Skip(1).ToArray();
    Assert.Equal(today, newPendingDays[0].ScheduledDate);
    Assert.Equal(cycle.TargetEndDate, newPendingDays[^1].ScheduledDate);

    var scheduledPending = newPendingDays.SelectMany(d => d.CanonicalChapterIndices).ToArray();
    Assert.DoesNotContain(500, scheduledPending);
    Assert.DoesNotContain(1000, scheduledPending);
    Assert.DoesNotContain(1301, scheduledPending);

    // Ordem canônica estritamente crescente preservada.
    for (var i = 1; i < scheduledPending.Length; i++)
    {
      Assert.True(scheduledPending[i] > scheduledPending[i - 1]);
    }

    Assert.Equal(BibleModule.ExpectedChapterCount - cycle.Completions.Count, scheduledPending.Length);
  }

  /// <summary>
  /// Garante que, com o prazo original vencido (<c>today &gt; TargetEndDate</c>), o recálculo sem nova data final
  /// retorna <c>BibleChallenge.DeadlineExpired</c> (<c>Validation</c>) e aceita nova data final válida.
  /// </summary>
  [Fact]
  public void RecalculatePace_handles_expired_deadline_and_validates_new_target_end_date()
  {
    var startDate = new DateOnly(2025, 1, 1);
    var weights = CreateCanonicalWeights();
    var cycle = BibleChallengeCycle.Start(Guid.NewGuid(), startDate, weights, FixedNowUtc).Value;

    var expiredToday = cycle.TargetEndDate.AddDays(5);

    var withoutNewDate = cycle.RecalculatePace(expiredToday, null, weights, FixedNowUtc);
    Assert.True(withoutNewDate.IsFailure);
    Assert.Equal("BibleChallenge.DeadlineExpired", withoutNewDate.Error.Code);
    Assert.Equal(ErrorType.Validation, withoutNewDate.Error.ErrorType);

    var pastNewDate = cycle.RecalculatePace(expiredToday, expiredToday.AddDays(-1), weights, FixedNowUtc);
    Assert.True(pastNewDate.IsFailure);
    Assert.Equal(BibleErrors.InvalidTargetEndDate.Code, pastNewDate.Error.Code);
    Assert.Equal(ErrorType.Validation, pastNewDate.Error.ErrorType);

    var validNewEndDate = expiredToday.AddDays(29); // 30 dias disponíveis
    var recalculated = cycle.RecalculatePace(expiredToday, validNewEndDate, weights, FixedNowUtc);
    Assert.True(recalculated.IsSuccess);
    Assert.True(recalculated.Value.TargetEndDateChanged);
    Assert.Equal(validNewEndDate, cycle.TargetEndDate);
    Assert.Equal(30, recalculated.Value.NewPendingDaysCount);
    Assert.Equal(2, cycle.CurrentScheduleVersion);
    Assert.Equal(1, cycle.RecalculationCount);
  }

  /// <summary>
  /// Garante que <see cref="BibleChallengeCycle.Archive"/> arquiva um ciclo ativo corretamente.
  /// </summary>
  [Fact]
  public void Archive_transitions_active_cycle_to_archived()
  {
    var cycle = BibleChallengeCycle.Start(
      Guid.NewGuid(),
      new DateOnly(2026, 3, 1),
      CreateCanonicalWeights(),
      FixedNowUtc).Value;

    var archiveTime = FixedNowUtc.AddDays(10);
    var result = cycle.Archive(archiveTime);

    Assert.True(result.IsSuccess);
    Assert.Equal(BibleChallengeStatus.Archived, cycle.Status);
    Assert.Equal(archiveTime, cycle.ArchivedAtUtc);
    Assert.Equal(archiveTime, cycle.UpdatedAtUtc);
  }
}
