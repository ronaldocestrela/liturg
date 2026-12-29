using Liturg.Modules.Bible.Application.Ingestion;
using Liturg.Modules.Bible.Domain;
using Liturg.Modules.Bible.Infrastructure.Persistence;
using Liturg.SharedKernel;
using Liturg.SharedKernel.Bible;
using Liturg.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Tests.Integration.Bible;

/// <summary>
/// Valida persistência SQL Server 2025 do repositório <see cref="SqlBibleChallengeRepository"/>,
/// índice único filtrado de ciclo ativo, concorrência otimista por <c>RowVersion</c>, reinício atômico
/// e catálogo leve de capítulos sem <c>VersesJson</c> (ADRs 0052 e 0053).
/// </summary>
[Collection(nameof(SqlIntegrationCollection))]
public sealed class SqlBibleChallengeRepositoryTests(SqlServerFixture sql)
{
  private BibleDbContext CreateDbContext()
  {
    var options = new DbContextOptionsBuilder<BibleDbContext>()
      .UseSqlServer(
        sql.ConnectionString,
        s => s.MigrationsAssembly(typeof(BibleDbContext).Assembly.GetName().Name))
      .Options;
    return new BibleDbContext(options);
  }

  /// <summary>
  /// Garante que o índice único filtrado <c>UX_BibleChallengeCycles_UserId_Active</c> impede dois ciclos ativos simultâneos
  /// para o mesmo usuário, retornando <see cref="BibleErrors.ActiveCycleAlreadyExists"/>.
  /// </summary>
  [Fact]
  public async Task AddCycleAsync_enforces_single_active_cycle_per_user_via_filtered_unique_index()
  {
    await using var db = CreateDbContext();
    await EnsureRealBibleCorpusSeededAsync(db);

    var userId = Guid.NewGuid();
    try
    {
      var textRepo = new SqlBibleTextRepository(db);
      var challengeRepo = new SqlBibleChallengeRepository(db);
      var weights = await textRepo.GetAllChapterWeightsAsync();

      var now = new DateTimeOffset(2026, 3, 1, 10, 0, 0, TimeSpan.Zero);
      var cycle1 = BibleChallengeCycle.Start(userId, new DateOnly(2026, 3, 1), weights, now).Value;
      var cycle2 = BibleChallengeCycle.Start(userId, new DateOnly(2026, 3, 2), weights, now.AddMinutes(1)).Value;

      var firstAdd = await challengeRepo.AddCycleAsync(cycle1);
      Assert.True(firstAdd.IsSuccess, firstAdd.IsFailure ? firstAdd.Error.Message : string.Empty);

      var secondAdd = await challengeRepo.AddCycleAsync(cycle2);
      Assert.True(secondAdd.IsFailure);
      Assert.Equal(BibleErrors.ActiveCycleAlreadyExists.Code, secondAdd.Error.Code);
      Assert.Equal(ErrorType.Conflict, secondAdd.Error.ErrorType);

      var loaded = await challengeRepo.GetActiveCycleByUserIdAsync(userId);
      Assert.NotNull(loaded);
      Assert.Equal(cycle1.Id, loaded.Id);
      Assert.Equal(BibleModule.DefaultPlanDays, loaded.ScheduleDays.Count);
      Assert.Empty(loaded.Completions);
      Assert.NotNull(loaded.RowVersion);
      Assert.NotEmpty(loaded.RowVersion);
    }
    finally
    {
      await CleanupUserCyclesAsync(db, userId);
    }
  }

  /// <summary>
  /// Garante persistência transacional de conclusões e recálculo de cronograma, além da detecção de conflito
  /// de concorrência otimista via <c>RowVersion</c> retornando <see cref="BibleErrors.ConcurrencyConflict"/>.
  /// </summary>
  [Fact]
  public async Task SaveCycleAsync_persists_completions_recalculation_and_detects_optimistic_concurrency()
  {
    await using var db = CreateDbContext();
    await EnsureRealBibleCorpusSeededAsync(db);

    var userId = Guid.NewGuid();
    try
    {
      var textRepo = new SqlBibleTextRepository(db);
      var challengeRepo = new SqlBibleChallengeRepository(db);
      var weights = await textRepo.GetAllChapterWeightsAsync();

      var startDate = new DateOnly(2026, 1, 1);
      var now = new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero);
      var initial = BibleChallengeCycle.Start(userId, startDate, weights, now).Value;
      Assert.True((await challengeRepo.AddCycleAsync(initial)).IsSuccess);

      var freshCopy = await challengeRepo.GetActiveCycleByUserIdAsync(userId);
      var staleCopy = await challengeRepo.GetActiveCycleByUserIdAsync(userId);
      Assert.NotNull(freshCopy);
      Assert.NotNull(staleCopy);

      // Atualiza freshCopy concluindo o dia 1 e salva.
      var completeDay1 = freshCopy.CompleteDay(1, startDate, now.AddHours(1));
      Assert.True(completeDay1.IsSuccess);
      var saveFresh = await challengeRepo.SaveCycleAsync(freshCopy);
      Assert.True(saveFresh.IsSuccess, saveFresh.IsFailure ? saveFresh.Error.Message : string.Empty);

      // Tenta salvar staleCopy com RowVersion antiga -> ConcurrencyConflict.
      var staleMutation = staleCopy.SetChapterCompletion(10, true, startDate, now.AddHours(2));
      Assert.True(staleMutation.IsSuccess);
      var saveStale = await challengeRepo.SaveCycleAsync(staleCopy);
      Assert.True(saveStale.IsFailure);
      Assert.Equal(BibleErrors.ConcurrencyConflict.Code, saveStale.Error.Code);
      Assert.Equal(ErrorType.Conflict, saveStale.Error.ErrorType);

      // Recarrega versão atual, recalcula ritmo por compressão e persiste nova versão do cronograma.
      var reloaded = await challengeRepo.GetActiveCycleByUserIdAsync(userId);
      Assert.NotNull(reloaded);
      var recalcResult = reloaded.RecalculatePace(
        new DateOnly(2026, 2, 1),
        newTargetEndDate: null,
        weights,
        now.AddDays(31));
      Assert.True(recalcResult.IsSuccess);

      var saveRecalc = await challengeRepo.SaveCycleAsync(reloaded);
      Assert.True(saveRecalc.IsSuccess, saveRecalc.IsFailure ? saveRecalc.Error.Message : string.Empty);

      var afterRecalc = await challengeRepo.GetActiveCycleByUserIdAsync(userId);
      Assert.NotNull(afterRecalc);
      Assert.Equal(2, afterRecalc.CurrentScheduleVersion);
      Assert.Equal(1, afterRecalc.RecalculationCount);
      Assert.Equal(reloaded.ScheduleDays.Count, afterRecalc.ScheduleDays.Count);
      Assert.Equal(reloaded.Completions.Count, afterRecalc.Completions.Count);
    }
    finally
    {
      await CleanupUserCyclesAsync(db, userId);
    }
  }

  /// <summary>
  /// Garante que <see cref="SqlBibleChallengeRepository.ArchiveAndStartNewCycleAsync"/> arquiva o ciclo anterior
  /// e insere o novo ciclo ativo na mesma transação, e que <see cref="SqlBibleChallengeRepository.ListCyclesByUserIdAsync"/>
  /// retorna resumos ordenados com <c>CurrentScheduleVersion</c>.
  /// </summary>
  [Fact]
  public async Task ArchiveAndStartNewCycleAsync_atomically_archives_active_and_lists_history_with_schedule_version()
  {
    await using var db = CreateDbContext();
    await EnsureRealBibleCorpusSeededAsync(db);

    var userId = Guid.NewGuid();
    try
    {
      var textRepo = new SqlBibleTextRepository(db);
      var challengeRepo = new SqlBibleChallengeRepository(db);
      var weights = await textRepo.GetAllChapterWeightsAsync();

      var t0 = new DateTimeOffset(2026, 1, 10, 9, 0, 0, TimeSpan.Zero);
      var cycle1 = BibleChallengeCycle.Start(userId, new DateOnly(2026, 1, 10), weights, t0).Value;
      Assert.True((await challengeRepo.AddCycleAsync(cycle1)).IsSuccess);

      var loadedCycle1 = await challengeRepo.GetActiveCycleByUserIdAsync(userId);
      Assert.NotNull(loadedCycle1);
      Assert.True(loadedCycle1.SetChapterCompletion(1, true, new DateOnly(2026, 1, 10), t0.AddMinutes(5)).IsSuccess);
      Assert.True((await challengeRepo.SaveCycleAsync(loadedCycle1)).IsSuccess);

      var toArchive = await challengeRepo.GetActiveCycleByUserIdAsync(userId);
      Assert.NotNull(toArchive);
      var t1 = t0.AddDays(5);
      Assert.True(toArchive.Archive(t1).IsSuccess);

      var cycle2 = BibleChallengeCycle.Start(userId, new DateOnly(2026, 1, 15), weights, t1).Value;
      var restartResult = await challengeRepo.ArchiveAndStartNewCycleAsync(toArchive, cycle2);
      Assert.True(restartResult.IsSuccess, restartResult.IsFailure ? restartResult.Error.Message : string.Empty);

      var currentActive = await challengeRepo.GetActiveCycleByUserIdAsync(userId);
      Assert.NotNull(currentActive);
      Assert.Equal(cycle2.Id, currentActive.Id);
      Assert.Equal(BibleChallengeStatus.Active, currentActive.Status);

      var summaries = await challengeRepo.ListCyclesByUserIdAsync(userId);
      Assert.Equal(2, summaries.Count);
      Assert.Equal(cycle2.Id, summaries[0].Id);
      Assert.Equal(BibleChallengeStatus.Active, summaries[0].Status);
      Assert.Equal(1, summaries[0].CurrentScheduleVersion);
      Assert.Equal(0, summaries[0].CompletedChapters);

      Assert.Equal(cycle1.Id, summaries[1].Id);
      Assert.Equal(BibleChallengeStatus.Archived, summaries[1].Status);
      Assert.Equal(1, summaries[1].CurrentScheduleVersion);
      Assert.Equal(1, summaries[1].CompletedChapters);
      Assert.NotNull(summaries[1].ArchivedAtUtc);
    }
    finally
    {
      await CleanupUserCyclesAsync(db, userId);
    }
  }

  /// <summary>
  /// Garante que <see cref="SqlBibleTextRepository.GetChapterCatalogAsync"/> retorna os 1.301 capítulos em ordem canônica
  /// com metadados leves (sem carregar <c>VersesJson</c>) e testamentos resolvidos pelo cânon católico.
  /// </summary>
  [Fact]
  public async Task GetChapterCatalogAsync_returns_1301_lightweight_entries_in_canonical_order()
  {
    await using var db = CreateDbContext();
    await EnsureRealBibleCorpusSeededAsync(db);

    var textRepo = new SqlBibleTextRepository(db);
    var catalog = await textRepo.GetChapterCatalogAsync();

    Assert.Equal(BibleModule.ExpectedChapterCount, catalog.Count);
    Assert.Equal(BibleModule.ExpectedVerseCount, catalog.Sum(c => c.VerseCount));
    Assert.Equal(1, catalog[0].CanonicalIndex);
    Assert.Equal("Gn", catalog[0].BookAbbreviation);
    Assert.Equal(Testament.OldTestament, catalog[0].Testament);
    Assert.Equal(BibleModule.ExpectedChapterCount, catalog[^1].CanonicalIndex);
    Assert.Equal("Ap", catalog[^1].BookAbbreviation);
    Assert.Equal(Testament.NewTestament, catalog[^1].Testament);
  }

  private static async Task EnsureRealBibleCorpusSeededAsync(BibleDbContext db)
  {
    await db.Database.MigrateAsync();

    var existingCount = await db.Chapters.CountAsync();
    if (existingCount == BibleModule.ExpectedChapterCount)
    {
      return;
    }

    var bibleJsonPath = LocateRealBibleJsonPath();
    await using var stream = File.OpenRead(bibleJsonPath);
    var parseResult = await BibleCorpusJsonSerializer.DeserializeAsync(stream);
    Assert.True(parseResult.IsSuccess, parseResult.IsFailure ? parseResult.Error.Message : string.Empty);

    var ingestionRepo = new SqlBibleIngestionRepository(db);
    var command = new IngestBibleCorpusCommand(ingestionRepo);
    var ingestResult = await command.ExecuteAsync(new IngestBibleCorpusRequest(parseResult.Value, DryRun: false));
    Assert.True(ingestResult.IsSuccess, ingestResult.IsFailure ? ingestResult.Error.Message : string.Empty);
  }

  private static async Task CleanupUserCyclesAsync(BibleDbContext db, Guid userId)
  {
    await db.ChallengeCycles
      .Where(c => c.UserId == userId)
      .ExecuteDeleteAsync();
  }

  private static string LocateRealBibleJsonPath()
  {
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null)
    {
      var candidate = Path.Combine(dir.FullName, "docs", "data_fonts", "biblia-catolica.json");
      if (File.Exists(candidate))
      {
        return candidate;
      }

      dir = dir.Parent;
    }

    throw new FileNotFoundException("Arquivo docs/data_fonts/biblia-catolica.json não encontrado a partir do diretório de testes.");
  }
}
