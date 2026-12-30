using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Bible.Infrastructure.Persistence;

/// <summary>
/// Implementação EF Core + SQL Server de <see cref="IBibleChallengeRepository"/> no schema <c>bible</c>.
/// </summary>
public sealed class SqlBibleChallengeRepository(BibleDbContext dbContext) : IBibleChallengeRepository
{
  private static readonly Error PersistenceFailure = new(
    "BibleChallenge.PersistenceFailure",
    "Não foi possível persistir os dados do Desafio da Bíblia no SQL Server.",
    ErrorType.ExternalFailure);

  /// <inheritdoc />
  public async Task<BibleChallengeCycle?> GetActiveCycleByUserIdAsync(
    Guid userId,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return null;
    }

    var cycleEntity = await dbContext.ChallengeCycles
      .AsNoTracking()
      .FirstOrDefaultAsync(
        c => c.UserId == userId && c.Status == BibleChallengeStatus.Active,
        cancellationToken);

    if (cycleEntity is null)
    {
      return null;
    }

    // Consultas separadas evitam explosão cartesiana entre os 365 dias e até 1.301 conclusões.
    var dayEntities = await dbContext.ChallengeScheduleDays
      .AsNoTracking()
      .Where(d => d.CycleId == cycleEntity.Id)
      .OrderBy(d => d.DayNumber)
      .ToListAsync(cancellationToken);

    var completionEntities = await dbContext.ChallengeCompletions
      .AsNoTracking()
      .Where(c => c.CycleId == cycleEntity.Id)
      .OrderBy(c => c.CanonicalChapterIndex)
      .ToListAsync(cancellationToken);

    var scheduleDays = dayEntities
      .Select(d => BibleChallengeScheduleDay.Rehydrate(
        d.CycleId,
        d.DayNumber,
        d.ScheduledDate,
        BibleChapterIndicesJsonSerializer.Deserialize(d.ChapterIndicesJson),
        d.TotalVerses))
      .ToArray();

    var completions = completionEntities
      .Select(c => BibleChapterCompletion.Rehydrate(
        c.CycleId,
        c.CanonicalChapterIndex,
        c.CompletedOnDate,
        c.CompletedAtUtc))
      .ToArray();

    return BibleChallengeCycle.Rehydrate(
      cycleEntity.Id,
      cycleEntity.UserId,
      cycleEntity.Status,
      cycleEntity.StartDate,
      cycleEntity.TargetEndDate,
      cycleEntity.CurrentScheduleVersion,
      cycleEntity.RecalculationCount,
      cycleEntity.StartedAtUtc,
      cycleEntity.CompletedAtUtc,
      cycleEntity.ArchivedAtUtc,
      cycleEntity.UpdatedAtUtc,
      cycleEntity.RowVersion,
      scheduleDays,
      completions);
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<BibleChallengeCycleSummary>> ListCyclesByUserIdAsync(
    Guid userId,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return [];
    }

    var rows = await dbContext.ChallengeCycles
      .AsNoTracking()
      .Where(c => c.UserId == userId)
      .OrderByDescending(c => c.StartedAtUtc)
      .Select(c => new BibleChallengeCycleSummary(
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
      .ToListAsync(cancellationToken);

    return rows;
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<BibleChallengeCycle>> ListCyclesWithDetailsByUserIdAsync(
    Guid userId,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return [];
    }

    var cycleEntities = await dbContext.ChallengeCycles
      .AsNoTracking()
      .Where(c => c.UserId == userId)
      .OrderByDescending(c => c.StartedAtUtc)
      .ToListAsync(cancellationToken);

    if (cycleEntities.Count == 0)
    {
      return [];
    }

    var cycleIds = cycleEntities.Select(c => c.Id).ToArray();

    // Consultas separadas evitam produto cartesiano entre dias e conclusões de múltiplos ciclos.
    var dayEntities = await dbContext.ChallengeScheduleDays
      .AsNoTracking()
      .Where(d => cycleIds.Contains(d.CycleId))
      .OrderBy(d => d.DayNumber)
      .ToListAsync(cancellationToken);

    var completionEntities = await dbContext.ChallengeCompletions
      .AsNoTracking()
      .Where(c => cycleIds.Contains(c.CycleId))
      .OrderBy(c => c.CanonicalChapterIndex)
      .ToListAsync(cancellationToken);

    var daysByCycle = dayEntities
      .GroupBy(d => d.CycleId)
      .ToDictionary(
        g => g.Key,
        g => g.Select(d => BibleChallengeScheduleDay.Rehydrate(
            d.CycleId,
            d.DayNumber,
            d.ScheduledDate,
            BibleChapterIndicesJsonSerializer.Deserialize(d.ChapterIndicesJson),
            d.TotalVerses))
          .ToArray());

    var completionsByCycle = completionEntities
      .GroupBy(c => c.CycleId)
      .ToDictionary(
        g => g.Key,
        g => g.Select(c => BibleChapterCompletion.Rehydrate(
            c.CycleId,
            c.CanonicalChapterIndex,
            c.CompletedOnDate,
            c.CompletedAtUtc))
          .ToArray());

    var result = new List<BibleChallengeCycle>(cycleEntities.Count);
    foreach (var cycleEntity in cycleEntities)
    {
      var scheduleDays = daysByCycle.TryGetValue(cycleEntity.Id, out var days)
        ? days
        : [];
      var completions = completionsByCycle.TryGetValue(cycleEntity.Id, out var comps)
        ? comps
        : [];

      result.Add(BibleChallengeCycle.Rehydrate(
        cycleEntity.Id,
        cycleEntity.UserId,
        cycleEntity.Status,
        cycleEntity.StartDate,
        cycleEntity.TargetEndDate,
        cycleEntity.CurrentScheduleVersion,
        cycleEntity.RecalculationCount,
        cycleEntity.StartedAtUtc,
        cycleEntity.CompletedAtUtc,
        cycleEntity.ArchivedAtUtc,
        cycleEntity.UpdatedAtUtc,
        cycleEntity.RowVersion,
        scheduleDays,
        completions));
    }

    return result;
  }

  /// <inheritdoc />
  public async Task<Result> AddCycleAsync(
    BibleChallengeCycle cycle,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(cycle);

    try
    {
      var entity = ToNewCycleEntity(cycle);
      dbContext.ChallengeCycles.Add(entity);
      await dbContext.SaveChangesAsync(cancellationToken);
      dbContext.ChangeTracker.Clear();
      return Result.Success();
    }
    catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
    {
      dbContext.ChangeTracker.Clear();
      return Result.Failure(BibleErrors.ActiveCycleAlreadyExists);
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      dbContext.ChangeTracker.Clear();
      return Result.Failure(PersistenceFailure);
    }
  }

  /// <inheritdoc />
  public async Task<Result> SaveCycleAsync(
    BibleChallengeCycle cycle,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(cycle);

    try
    {
      await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

      var entity = await dbContext.ChallengeCycles
        .FirstOrDefaultAsync(c => c.Id == cycle.Id, cancellationToken);

      if (entity is null)
      {
        await transaction.RollbackAsync(cancellationToken);
        return Result.Failure(BibleErrors.ActiveCycleNotFound);
      }

      if (cycle.RowVersion is { Length: > 0 })
      {
        dbContext.Entry(entity).Property(e => e.RowVersion).OriginalValue = cycle.RowVersion;
      }

      var scheduleChanged = entity.CurrentScheduleVersion != cycle.CurrentScheduleVersion;

      entity.Status = cycle.Status;
      entity.TargetEndDate = cycle.TargetEndDate;
      entity.CurrentScheduleVersion = cycle.CurrentScheduleVersion;
      entity.RecalculationCount = cycle.RecalculationCount;
      entity.CompletedAtUtc = cycle.CompletedAtUtc;
      entity.ArchivedAtUtc = cycle.ArchivedAtUtc;
      entity.UpdatedAtUtc = cycle.UpdatedAtUtc;

      if (cycle.RowVersion is { Length: > 0 })
      {
        // Garante emissão do UPDATE na raiz do agregado para validar RowVersion mesmo quando apenas filhos mudaram.
        dbContext.Entry(entity).Property(e => e.UpdatedAtUtc).IsModified = true;
      }

      var existingCompletions = await dbContext.ChallengeCompletions
        .Where(c => c.CycleId == cycle.Id)
        .ToDictionaryAsync(c => c.CanonicalChapterIndex, cancellationToken);

      var desiredCompletions = cycle.Completions
        .ToDictionary(c => c.CanonicalChapterIndex);

      foreach (var existing in existingCompletions.Values)
      {
        if (!desiredCompletions.ContainsKey(existing.CanonicalChapterIndex))
        {
          dbContext.ChallengeCompletions.Remove(existing);
        }
      }

      foreach (var desired in desiredCompletions.Values)
      {
        if (!existingCompletions.ContainsKey(desired.CanonicalChapterIndex))
        {
          dbContext.ChallengeCompletions.Add(
            new BibleChapterCompletionEntity
            {
              CycleId = desired.CycleId,
              CanonicalChapterIndex = desired.CanonicalChapterIndex,
              CompletedOnDate = desired.CompletedOnDate,
              CompletedAtUtc = desired.CompletedAtUtc
            });
        }
      }

      if (scheduleChanged)
      {
        await dbContext.ChallengeScheduleDays
          .Where(d => d.CycleId == cycle.Id)
          .ExecuteDeleteAsync(cancellationToken);

        foreach (var day in cycle.ScheduleDays)
        {
          dbContext.ChallengeScheduleDays.Add(ToScheduleDayEntity(day));
        }
      }

      await dbContext.SaveChangesAsync(cancellationToken);
      await transaction.CommitAsync(cancellationToken);
      dbContext.ChangeTracker.Clear();
      return Result.Success();
    }
    catch (DbUpdateConcurrencyException)
    {
      dbContext.ChangeTracker.Clear();
      return Result.Failure(BibleErrors.ConcurrencyConflict);
    }
    catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
    {
      dbContext.ChangeTracker.Clear();
      return Result.Failure(BibleErrors.ConcurrencyConflict);
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      dbContext.ChangeTracker.Clear();
      return Result.Failure(PersistenceFailure);
    }
  }

  /// <inheritdoc />
  public async Task<Result> ArchiveAndStartNewCycleAsync(
    BibleChallengeCycle? activeCycleToArchive,
    BibleChallengeCycle newCycle,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(newCycle);

    try
    {
      await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

      if (activeCycleToArchive is not null)
      {
        var existing = await dbContext.ChallengeCycles
          .FirstOrDefaultAsync(c => c.Id == activeCycleToArchive.Id, cancellationToken);

        if (existing is null)
        {
          await transaction.RollbackAsync(cancellationToken);
          return Result.Failure(BibleErrors.ActiveCycleNotFound);
        }

        if (activeCycleToArchive.RowVersion is { Length: > 0 })
        {
          dbContext.Entry(existing).Property(e => e.RowVersion).OriginalValue = activeCycleToArchive.RowVersion;
        }

        existing.Status = activeCycleToArchive.Status;
        existing.ArchivedAtUtc = activeCycleToArchive.ArchivedAtUtc;
        existing.UpdatedAtUtc = activeCycleToArchive.UpdatedAtUtc;

        // Salva o arquivamento primeiro para liberar o índice único filtrado UX_BibleChallengeCycles_UserId_Active.
        await dbContext.SaveChangesAsync(cancellationToken);
      }

      var newEntity = ToNewCycleEntity(newCycle);
      dbContext.ChallengeCycles.Add(newEntity);

      await dbContext.SaveChangesAsync(cancellationToken);
      await transaction.CommitAsync(cancellationToken);
      dbContext.ChangeTracker.Clear();
      return Result.Success();
    }
    catch (DbUpdateConcurrencyException)
    {
      dbContext.ChangeTracker.Clear();
      return Result.Failure(BibleErrors.ConcurrencyConflict);
    }
    catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
    {
      dbContext.ChangeTracker.Clear();
      return Result.Failure(BibleErrors.ActiveCycleAlreadyExists);
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      dbContext.ChangeTracker.Clear();
      return Result.Failure(PersistenceFailure);
    }
  }

  private static BibleChallengeCycleEntity ToNewCycleEntity(BibleChallengeCycle cycle)
  {
    var entity = new BibleChallengeCycleEntity
    {
      Id = cycle.Id,
      UserId = cycle.UserId,
      Status = cycle.Status,
      StartDate = cycle.StartDate,
      TargetEndDate = cycle.TargetEndDate,
      CurrentScheduleVersion = cycle.CurrentScheduleVersion,
      RecalculationCount = cycle.RecalculationCount,
      StartedAtUtc = cycle.StartedAtUtc,
      CompletedAtUtc = cycle.CompletedAtUtc,
      ArchivedAtUtc = cycle.ArchivedAtUtc,
      UpdatedAtUtc = cycle.UpdatedAtUtc
    };

    foreach (var day in cycle.ScheduleDays)
    {
      entity.ScheduleDays.Add(ToScheduleDayEntity(day));
    }

    foreach (var completion in cycle.Completions)
    {
      entity.Completions.Add(
        new BibleChapterCompletionEntity
        {
          CycleId = completion.CycleId,
          CanonicalChapterIndex = completion.CanonicalChapterIndex,
          CompletedOnDate = completion.CompletedOnDate,
          CompletedAtUtc = completion.CompletedAtUtc
        });
    }

    return entity;
  }

  private static BibleChallengeScheduleDayEntity ToScheduleDayEntity(BibleChallengeScheduleDay day) =>
    new()
    {
      CycleId = day.CycleId,
      DayNumber = day.DayNumber,
      ScheduledDate = day.ScheduledDate,
      ChapterIndicesJson = BibleChapterIndicesJsonSerializer.Serialize(day.CanonicalChapterIndices),
      TotalVerses = day.TotalVerses
    };

  private static bool IsUniqueConstraintViolation(DbUpdateException exception) =>
    exception.InnerException is SqlException sqlEx && sqlEx.Number is 2601 or 2627;
}
