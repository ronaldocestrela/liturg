using Liturg.Modules.Bible.Application.Challenge;
using Liturg.Modules.Bible.Application.Reading;
using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel;
using Liturg.SharedKernel.Bible;

namespace Liturg.Tests.Unit.Bible;

/// <summary>
/// Testes unitários dos 10 casos de uso da camada Application do Desafio da Bíblia em 1 Ano.
/// </summary>
public sealed class BibleChallengeApplicationTests
{
  private static readonly DateTimeOffset FixedNowUtc = new(2026, 3, 15, 12, 0, 0, TimeSpan.Zero);
  private static readonly DateOnly FixedToday = new(2026, 3, 15);

  [Fact]
  public async Task StartBibleChallengeCommand_starts_cycle_with_default_and_custom_date()
  {
    var challengeRepo = new InMemoryBibleChallengeRepository();
    var textRepo = InMemoryBibleTextRepository.CreateFullCanon();
    var clock = new FixedTimeProvider(FixedNowUtc);
    var command = new StartBibleChallengeCommand(challengeRepo, textRepo, clock);
    var userId = Guid.NewGuid();

    var result = await command.ExecuteAsync(userId, startDate: new DateOnly(2026, 3, 10), referenceDate: FixedToday);

    Assert.True(result.IsSuccess);
    Assert.True(result.Value.HasActiveChallenge);
    Assert.NotNull(result.Value.ActiveCycle);
    Assert.Equal(new DateOnly(2026, 3, 10), result.Value.ActiveCycle!.StartDate);
    Assert.Equal(new DateOnly(2027, 3, 9), result.Value.ActiveCycle.TargetEndDate);
    Assert.Equal(73, result.Value.BookProgress.Count);
    Assert.Equal(2, result.Value.TestamentProgress.Count);
    Assert.NotNull(result.Value.TodayReading);

    var duplicate = await command.ExecuteAsync(userId);
    Assert.True(duplicate.IsFailure);
    Assert.Equal(BibleErrors.ActiveCycleAlreadyExists.Code, duplicate.Error.Code);
    Assert.Equal(ErrorType.Conflict, duplicate.Error.ErrorType);
  }

  [Fact]
  public async Task StartBibleChallengeCommand_fails_when_catalog_not_ingested()
  {
    var challengeRepo = new InMemoryBibleChallengeRepository();
    var textRepo = new InMemoryBibleTextRepository([], [], []);
    var command = new StartBibleChallengeCommand(challengeRepo, textRepo, new FixedTimeProvider(FixedNowUtc));

    var result = await command.ExecuteAsync(Guid.NewGuid());

    Assert.True(result.IsFailure);
    Assert.Equal(BibleErrors.BibleCatalogNotIngested.Code, result.Error.Code);
  }

  [Fact]
  public async Task GetActiveBibleChallengeQuery_returns_no_active_with_history_counts()
  {
    var challengeRepo = new InMemoryBibleChallengeRepository();
    var textRepo = InMemoryBibleTextRepository.CreateFullCanon();
    var clock = new FixedTimeProvider(FixedNowUtc);
    var userId = Guid.NewGuid();

    // Inicia e arquiva um ciclo para popular histórico.
    var cycle = BibleChallengeCycle.Start(userId, FixedToday, textRepo.Weights, FixedNowUtc.AddDays(-10)).Value;
    Assert.True(cycle.Archive(FixedNowUtc.AddDays(-5)).IsSuccess);
    challengeRepo.SeedCycle(cycle);

    var query = new GetActiveBibleChallengeQuery(challengeRepo, textRepo, clock);
    var result = await query.ExecuteAsync(userId, FixedToday);

    Assert.True(result.IsSuccess);
    Assert.False(result.Value.HasActiveChallenge);
    Assert.Null(result.Value.ActiveCycle);
    Assert.Equal(1, result.Value.PreviousCyclesCount);
    Assert.Equal(0, result.Value.CompletedCyclesCount);
  }

  [Fact]
  public async Task GetBibleChallengeScheduleQuery_supports_full_pagination_and_status_filters()
  {
    var challengeRepo = new InMemoryBibleChallengeRepository();
    var textRepo = InMemoryBibleTextRepository.CreateFullCanon();
    var userId = Guid.NewGuid();
    var cycle = BibleChallengeCycle.Start(userId, FixedToday, textRepo.Weights, FixedNowUtc).Value;
    Assert.True(cycle.CompleteDay(1, FixedToday, FixedNowUtc).IsSuccess);
    challengeRepo.SeedCycle(cycle);

    var query = new GetBibleChallengeScheduleQuery(challengeRepo, textRepo);

    var full = await query.ExecuteAsync(userId);
    Assert.True(full.IsSuccess);
    Assert.Equal(365, full.Value.TotalDays);
    Assert.Equal(365, full.Value.Days.Count);

    var completedOnly = await query.ExecuteAsync(userId, statusFilter: "concluidos");
    Assert.True(completedOnly.IsSuccess);
    Assert.Equal(1, completedOnly.Value.TotalDays);
    Assert.Single(completedOnly.Value.Days);
    Assert.True(completedOnly.Value.Days[0].IsCompleted);

    var pagedPending = await query.ExecuteAsync(userId, page: 2, pageSize: 10, statusFilter: "pendentes");
    Assert.True(pagedPending.IsSuccess);
    Assert.Equal(364, pagedPending.Value.TotalDays);
    Assert.Equal(10, pagedPending.Value.Days.Count);
    Assert.Equal(12, pagedPending.Value.Days[0].DayNumber);

    var invalidPage = await query.ExecuteAsync(userId, page: 0);
    Assert.True(invalidPage.IsFailure);
    Assert.Equal(ErrorType.Validation, invalidPage.Error.ErrorType);

    var invalidFilter = await query.ExecuteAsync(userId, statusFilter: "invalido");
    Assert.True(invalidFilter.IsFailure);
    Assert.Equal(ErrorType.Validation, invalidFilter.Error.ErrorType);
  }

  [Fact]
  public async Task GetBibleChapterTextQuery_resolves_by_canonical_index_and_reference()
  {
    var textRepo = InMemoryBibleTextRepository.CreateFullCanon();
    var query = new GetBibleChapterTextQuery(textRepo);

    var byIndex = await query.ExecuteByCanonicalIndexAsync(1);
    Assert.True(byIndex.IsSuccess);
    Assert.Equal(1, byIndex.Value.CanonicalIndex);
    Assert.Equal("Gn", byIndex.Value.BookAbbreviation);
    Assert.NotEmpty(byIndex.Value.ContentHash);
    Assert.NotEmpty(byIndex.Value.Verses);

    var byRef = await query.ExecuteByReferenceAsync("Gn", 1);
    Assert.True(byRef.IsSuccess);
    Assert.Equal(1, byRef.Value.CanonicalIndex);

    var invalidIndex = await query.ExecuteByCanonicalIndexAsync(0);
    Assert.True(invalidIndex.IsFailure);
    Assert.Equal(BibleErrors.InvalidCanonicalChapterIndex.Code, invalidIndex.Error.Code);

    var missingRef = await query.ExecuteByReferenceAsync("Gn", 999);
    Assert.True(missingRef.IsFailure);
    Assert.Equal(BibleErrors.ChapterNotFound.Code, missingRef.Error.Code);
  }

  [Fact]
  public async Task GetBibleDayReadingQuery_returns_batch_chapters_and_validates_day_number()
  {
    var challengeRepo = new InMemoryBibleChallengeRepository();
    var textRepo = InMemoryBibleTextRepository.CreateFullCanon();
    var userId = Guid.NewGuid();
    var cycle = BibleChallengeCycle.Start(userId, FixedToday, textRepo.Weights, FixedNowUtc).Value;
    var firstChapterOfDay1 = cycle.ScheduleDays[0].CanonicalChapterIndices[0];
    Assert.True(cycle.SetChapterCompletion(firstChapterOfDay1, true, FixedToday, FixedNowUtc).IsSuccess);
    challengeRepo.SeedCycle(cycle);

    var query = new GetBibleDayReadingQuery(challengeRepo, textRepo);

    var day1 = await query.ExecuteAsync(userId, 1);
    Assert.True(day1.IsSuccess);
    Assert.Equal(1, day1.Value.DayNumber);
    Assert.Equal(cycle.ScheduleDays[0].CanonicalChapterIndices.Count, day1.Value.Chapters.Count);
    Assert.True(day1.Value.Chapters[0].IsCompleted);
    Assert.NotEmpty(day1.Value.Chapters[0].Chapter.Verses);

    var invalidDay = await query.ExecuteAsync(userId, 0);
    Assert.True(invalidDay.IsFailure);
    Assert.Equal(BibleErrors.InvalidDayNumber.Code, invalidDay.Error.Code);

    var missingDay = await query.ExecuteAsync(userId, 999);
    Assert.True(missingDay.IsFailure);
    Assert.Equal(BibleErrors.ScheduleDayNotFound.Code, missingDay.Error.Code);
  }

  [Fact]
  public async Task SetChapterCompletionCommand_is_idempotent_and_detects_day_and_cycle_completion()
  {
    var challengeRepo = new InMemoryBibleChallengeRepository();
    var textRepo = InMemoryBibleTextRepository.CreateFullCanon();
    var clock = new FixedTimeProvider(FixedNowUtc);
    var userId = Guid.NewGuid();
    var cycle = BibleChallengeCycle.Start(userId, FixedToday, textRepo.Weights, FixedNowUtc).Value;
    challengeRepo.SeedCycle(cycle);

    var command = new SetChapterCompletionCommand(challengeRepo, clock);
    var day1Chapters = cycle.ScheduleDays[0].CanonicalChapterIndices;

    for (var i = 0; i < day1Chapters.Count - 1; i++)
    {
      var step = await command.ExecuteAsync(userId, day1Chapters[i], true, FixedToday);
      Assert.True(step.IsSuccess);
      Assert.False(step.Value.DayJustCompleted);
    }

    var lastOfDay1 = await command.ExecuteAsync(userId, day1Chapters[^1], true, FixedToday);
    Assert.True(lastOfDay1.IsSuccess);
    Assert.True(lastOfDay1.Value.DayJustCompleted);
    Assert.True(lastOfDay1.Value.AssociatedDayCompleted);
    var saveCountAfterMark = challengeRepo.SaveCount;

    // Re-marcar o mesmo capítulo é idempotente e não dispara novo SaveCycleAsync.
    var idempotent = await command.ExecuteAsync(userId, day1Chapters[^1], true, FixedToday);
    Assert.True(idempotent.IsSuccess);
    Assert.False(idempotent.Value.DayJustCompleted);
    Assert.Equal(saveCountAfterMark, challengeRepo.SaveCount);

    // Concluir até o 1.300º capítulo e fechar o ciclo no 1.301º.
    for (var idx = 1; idx < BibleModule.ExpectedChapterCount; idx++)
    {
      if (!cycle.IsChapterCompleted(idx))
      {
        Assert.True(cycle.SetChapterCompletion(idx, true, FixedToday, FixedNowUtc).IsSuccess);
      }
    }

    var finalChapter = await command.ExecuteAsync(userId, BibleModule.ExpectedChapterCount, true, FixedToday);
    Assert.True(finalChapter.IsSuccess);
    Assert.True(finalChapter.Value.CycleJustCompleted);
    Assert.Equal(nameof(BibleChallengeStatus.Completed), finalChapter.Value.CycleStatus);
    Assert.Equal(BibleModule.ExpectedChapterCount, finalChapter.Value.CompletedChapters);
  }

  [Fact]
  public async Task CompleteChallengeDayCommand_completes_day_and_is_idempotent()
  {
    var challengeRepo = new InMemoryBibleChallengeRepository();
    var textRepo = InMemoryBibleTextRepository.CreateFullCanon();
    var userId = Guid.NewGuid();
    var cycle = BibleChallengeCycle.Start(userId, FixedToday, textRepo.Weights, FixedNowUtc).Value;
    challengeRepo.SeedCycle(cycle);

    var command = new CompleteChallengeDayCommand(challengeRepo, new FixedTimeProvider(FixedNowUtc));

    var first = await command.ExecuteAsync(userId, 1, FixedToday);
    Assert.True(first.IsSuccess);
    Assert.True(first.Value.DayJustCompleted);
    Assert.Equal(cycle.ScheduleDays[0].CanonicalChapterIndices.Count, first.Value.NewlyCompletedChapterIndices.Count);
    var saveCount = challengeRepo.SaveCount;

    var second = await command.ExecuteAsync(userId, 1, FixedToday);
    Assert.True(second.IsSuccess);
    Assert.False(second.Value.DayJustCompleted);
    Assert.Empty(second.Value.NewlyCompletedChapterIndices);
    Assert.Equal(saveCount, challengeRepo.SaveCount);
  }

  [Fact]
  public async Task RecalculateBibleChallengePaceCommand_handles_preview_apply_and_expired_deadline()
  {
    var challengeRepo = new InMemoryBibleChallengeRepository();
    var textRepo = InMemoryBibleTextRepository.CreateFullCanon();
    var userId = Guid.NewGuid();
    var startDate = new DateOnly(2026, 1, 1);
    var cycle = BibleChallengeCycle.Start(userId, startDate, textRepo.Weights, FixedNowUtc).Value;
    Assert.True(cycle.CompleteDay(1, startDate, FixedNowUtc).IsSuccess);
    challengeRepo.SeedCycle(cycle);

    var command = new RecalculateBibleChallengePaceCommand(challengeRepo, textRepo, new FixedTimeProvider(FixedNowUtc));

    // Preview não persiste nem incrementa versão.
    var preview = await command.ExecuteAsync(userId, referenceDate: new DateOnly(2026, 6, 1), previewOnly: true);
    Assert.True(preview.IsSuccess);
    Assert.True(preview.Value.PreviewOnly);
    Assert.Equal(1, preview.Value.ScheduleVersion);
    Assert.Equal(0, challengeRepo.SaveCount);
    Assert.True(preview.Value.MaxChaptersInSingleDay >= 1);

    // Apply persiste e incrementa versão/contador.
    var applied = await command.ExecuteAsync(userId, referenceDate: new DateOnly(2026, 6, 1), previewOnly: false);
    Assert.True(applied.IsSuccess);
    Assert.False(applied.Value.PreviewOnly);
    Assert.Equal(2, applied.Value.ScheduleVersion);
    Assert.Equal(1, applied.Value.RecalculationCount);
    Assert.Equal(1, challengeRepo.SaveCount);

    // Prazo vencido sem nova data final -> BibleChallenge.DeadlineExpired (400).
    var expired = await command.ExecuteAsync(userId, referenceDate: new DateOnly(2027, 2, 1), previewOnly: false);
    Assert.True(expired.IsFailure);
    Assert.Equal(BibleErrors.DeadlineExpired.Code, expired.Error.Code);

    // Prazo vencido com nova data final válida -> sucesso.
    var extended = await command.ExecuteAsync(
      userId,
      newTargetEndDate: new DateOnly(2027, 4, 1),
      referenceDate: new DateOnly(2027, 2, 1),
      previewOnly: false);
    Assert.True(extended.IsSuccess);
    Assert.True(extended.Value.TargetEndDateChanged);
    Assert.Equal(new DateOnly(2027, 4, 1), extended.Value.EffectiveTargetEndDate);
  }

  [Fact]
  public async Task RestartBibleChallengeCommand_and_ListBibleChallengeCyclesQuery_archive_and_list_history()
  {
    var challengeRepo = new InMemoryBibleChallengeRepository();
    var textRepo = InMemoryBibleTextRepository.CreateFullCanon();
    var clock = new FixedTimeProvider(FixedNowUtc);
    var userId = Guid.NewGuid();

    var initialCycle = BibleChallengeCycle.Start(userId, FixedToday.AddDays(-30), textRepo.Weights, FixedNowUtc.AddDays(-30)).Value;
    challengeRepo.SeedCycle(initialCycle);

    var restart = new RestartBibleChallengeCommand(challengeRepo, textRepo, clock);
    var restartResult = await restart.ExecuteAsync(userId, startDate: FixedToday, referenceDate: FixedToday);

    Assert.True(restartResult.IsSuccess);
    Assert.Equal(initialCycle.Id, restartResult.Value.ArchivedCycleId);
    Assert.True(restartResult.Value.NewChallenge.HasActiveChallenge);
    Assert.NotEqual(initialCycle.Id, restartResult.Value.NewChallenge.ActiveCycle!.Id);
    Assert.Equal(1, restartResult.Value.NewChallenge.PreviousCyclesCount);

    var listQuery = new ListBibleChallengeCyclesQuery(challengeRepo);
    var historyResult = await listQuery.ExecuteAsync(userId);

    Assert.True(historyResult.IsSuccess);
    var archived = Assert.Single(historyResult.Value);
    Assert.Equal(initialCycle.Id, archived.Id);
    Assert.Equal(nameof(BibleChallengeStatus.Archived), archived.Status);
  }

  private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
  {
    public override DateTimeOffset GetUtcNow() => utcNow;
  }

  private sealed class InMemoryBibleChallengeRepository : IBibleChallengeRepository
  {
    private readonly List<BibleChallengeCycle> _cycles = [];

    public int SaveCount { get; private set; }

    public void SeedCycle(BibleChallengeCycle cycle) => _cycles.Add(cycle);

    public Task<BibleChallengeCycle?> GetActiveCycleByUserIdAsync(
      Guid userId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(_cycles.FirstOrDefault(c => c.UserId == userId && c.Status == BibleChallengeStatus.Active));

    public Task<IReadOnlyList<BibleChallengeCycleSummary>> ListCyclesByUserIdAsync(
      Guid userId,
      CancellationToken cancellationToken = default)
    {
      IReadOnlyList<BibleChallengeCycleSummary> list = _cycles
        .Where(c => c.UserId == userId)
        .OrderByDescending(c => c.StartedAtUtc)
        .Select(static c => new BibleChallengeCycleSummary(
          c.Id,
          c.Status,
          c.StartDate,
          c.TargetEndDate,
          c.CurrentScheduleVersion,
          c.Completions.Count,
          BibleModule.ExpectedChapterCount,
          c.RecalculationCount,
          c.StartedAtUtc,
          c.CompletedAtUtc,
          c.ArchivedAtUtc))
        .ToArray();

      return Task.FromResult(list);
    }

    public Task<IReadOnlyList<BibleChallengeCycle>> ListCyclesWithDetailsByUserIdAsync(
      Guid userId,
      CancellationToken cancellationToken = default)
    {
      IReadOnlyList<BibleChallengeCycle> list = _cycles
        .Where(c => c.UserId == userId)
        .OrderByDescending(c => c.StartedAtUtc)
        .ToArray();

      return Task.FromResult(list);
    }

    public Task<Result> AddCycleAsync(
      BibleChallengeCycle cycle,
      CancellationToken cancellationToken = default)
    {
      if (_cycles.Any(c => c.UserId == cycle.UserId && c.Status == BibleChallengeStatus.Active))
      {
        return Task.FromResult(Result.Failure(BibleErrors.ActiveCycleAlreadyExists));
      }

      _cycles.Add(cycle);
      return Task.FromResult(Result.Success());
    }

    public Task<Result> SaveCycleAsync(
      BibleChallengeCycle cycle,
      CancellationToken cancellationToken = default)
    {
      SaveCount++;
      return Task.FromResult(Result.Success());
    }

    public Task<Result> ArchiveAndStartNewCycleAsync(
      BibleChallengeCycle? activeCycleToArchive,
      BibleChallengeCycle newCycle,
      CancellationToken cancellationToken = default)
    {
      _cycles.Add(newCycle);
      return Task.FromResult(Result.Success());
    }
  }

  private sealed class InMemoryBibleTextRepository(
    IReadOnlyList<BibleBook> books,
    IReadOnlyList<BibleChapter> chapters,
    IReadOnlyList<BibleChapterCatalogEntry> catalog) : IBibleTextRepository
  {
    public IReadOnlyList<BibleChapterWeight> Weights { get; } = catalog
      .Select(static c => new BibleChapterWeight(c.CanonicalIndex, c.VerseCount))
      .ToArray();

    public static InMemoryBibleTextRepository CreateFullCanon()
    {
      var books = new List<BibleBook>(BibleModule.ExpectedBookCount);
      var chapters = new List<BibleChapter>(BibleModule.ExpectedChapterCount);
      var catalog = new List<BibleChapterCatalogEntry>(BibleModule.ExpectedChapterCount);

      // Distribui 1.301 capítulos nos 73 livros oficiais do cânon católico (base 17 + sobra nos primeiros livros).
      var baseChaptersPerBook = BibleModule.ExpectedChapterCount / CatholicBibleCanon.Books.Count;
      var remainder = BibleModule.ExpectedChapterCount % CatholicBibleCanon.Books.Count;
      var canonicalIndex = 1;

      for (var i = 0; i < CatholicBibleCanon.Books.Count; i++)
      {
        var canonicalBook = CatholicBibleCanon.Books[i];
        var chapterCount = baseChaptersPerBook + (i < remainder ? 1 : 0);
        var bookVerses = 0;

        for (var ch = 1; ch <= chapterCount; ch++)
        {
          var verseCount = 20 + (canonicalIndex % 15);
          var verses = Enumerable.Range(1, verseCount)
            .Select(v => new BibleVerse(v, $"Texto do versículo {v} de {canonicalBook.Abbreviation} {ch}."))
            .ToArray();

          var chapter = BibleChapter.Create(
            canonicalIndex,
            canonicalBook.Order,
            canonicalBook.Abbreviation,
            canonicalBook.CanonicalName,
            ch,
            "biblia-test-v1",
            "Bíblia Sagrada Católica (Edição D)",
            verses).Value;

          chapters.Add(chapter);
          catalog.Add(
            new BibleChapterCatalogEntry(
              canonicalIndex,
              canonicalBook.Order,
              canonicalBook.Abbreviation,
              canonicalBook.CanonicalName,
              canonicalBook.Testament,
              ch,
              verseCount));

          bookVerses += verseCount;
          canonicalIndex++;
        }

        books.Add(
          BibleBook.Create(
            canonicalBook.Order,
            canonicalBook.Abbreviation,
            canonicalBook.CanonicalName,
            canonicalBook.Testament,
            canonicalBook.IsDeuterocanonical,
            chapterCount,
            bookVerses).Value);
      }

      return new InMemoryBibleTextRepository(books, chapters, catalog);
    }

    public Task<IReadOnlyList<BibleBook>> GetAllBooksAsync(CancellationToken cancellationToken = default) =>
      Task.FromResult(books);

    public Task<BibleBook?> GetBookByOrderAsync(int bookOrder, CancellationToken cancellationToken = default) =>
      Task.FromResult(books.FirstOrDefault(b => b.Order == bookOrder));

    public Task<BibleBook?> GetBookByAbbreviationAsync(string abbreviation, CancellationToken cancellationToken = default) =>
      Task.FromResult(books.FirstOrDefault(b => string.Equals(b.Abbreviation, abbreviation, StringComparison.OrdinalIgnoreCase)));

    public Task<BibleChapter?> GetChapterByCanonicalIndexAsync(int canonicalIndex, CancellationToken cancellationToken = default) =>
      Task.FromResult(chapters.FirstOrDefault(c => c.CanonicalIndex == canonicalIndex));

    public Task<BibleChapter?> GetChapterAsync(int bookOrder, int chapterNumber, CancellationToken cancellationToken = default) =>
      Task.FromResult(chapters.FirstOrDefault(c => c.BookOrder == bookOrder && c.ChapterNumber == chapterNumber));

    public Task<BibleChapter?> GetChapterByAbbreviationAsync(
      string bookAbbreviation,
      int chapterNumber,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(
        chapters.FirstOrDefault(c =>
          string.Equals(c.BookAbbreviation, bookAbbreviation, StringComparison.OrdinalIgnoreCase) &&
          c.ChapterNumber == chapterNumber));

    public Task<IReadOnlyList<BibleChapter>> GetChaptersByCanonicalIndicesAsync(
      IReadOnlyCollection<int> canonicalIndices,
      CancellationToken cancellationToken = default)
    {
      var set = canonicalIndices.ToHashSet();
      IReadOnlyList<BibleChapter> list = chapters
        .Where(c => set.Contains(c.CanonicalIndex))
        .OrderBy(c => c.CanonicalIndex)
        .ToArray();
      return Task.FromResult(list);
    }

    public Task<IReadOnlyList<BibleChapterWeight>> GetAllChapterWeightsAsync(CancellationToken cancellationToken = default) =>
      Task.FromResult(Weights);

    public Task<IReadOnlyList<BibleChapterCatalogEntry>> GetChapterCatalogAsync(CancellationToken cancellationToken = default) =>
      Task.FromResult(catalog);
  }
}
