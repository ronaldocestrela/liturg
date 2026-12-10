using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Subscriptions.Infrastructure.Persistence;

/// <summary>
/// Repositório SQL Server do módulo Subscriptions apoiado por <see cref="SubscriptionsDbContext"/>.
/// </summary>
public sealed class SqlSubscriptionRepository(SubscriptionsDbContext db) : ISubscriptionRepository
{
  /// <inheritdoc />
  public async Task<Subscription?> GetLatestByUserIdAsync(
    Guid userId,
    CancellationToken cancellationToken = default)
  {
    var entity = await db.Subscriptions
      .AsNoTracking()
      .Where(s => s.UserId == userId)
      .OrderByDescending(s => s.UpdatedAtUtc)
      .ThenByDescending(s => s.CurrentPeriodEndUtc)
      .FirstOrDefaultAsync(cancellationToken);

    return entity is null ? null : MapToDomain(entity);
  }

  /// <inheritdoc />
  public async Task<Subscription?> GetByExternalIdAsync(
    SubscriptionProvider provider,
    ExternalSubscriptionId externalSubscriptionId,
    CancellationToken cancellationToken = default)
  {
    var providerValue = (int)provider;
    var externalIdValue = externalSubscriptionId.Value;

    var entity = await db.Subscriptions
      .AsNoTracking()
      .FirstOrDefaultAsync(
        s => s.Provider == providerValue && s.ExternalSubscriptionId == externalIdValue,
        cancellationToken);

    return entity is null ? null : MapToDomain(entity);
  }

  /// <inheritdoc />
  public async Task<Result> UpsertAsync(
    Subscription subscription,
    CancellationToken cancellationToken = default)
  {
    var existing = await db.Subscriptions
      .FirstOrDefaultAsync(s => s.Id == subscription.Id, cancellationToken);

    if (existing is null)
    {
      db.Subscriptions.Add(MapToEntity(subscription));
    }
    else
    {
      existing.PlanCode = subscription.PlanCode.Value;
      existing.Status = (int)subscription.Status;
      existing.CurrentPeriodEndUtc = subscription.CurrentPeriodEndUtc;
      existing.UpdatedAtUtc = subscription.UpdatedAtUtc;
    }

    try
    {
      await db.SaveChangesAsync(cancellationToken);
      return Result.Success();
    }
    catch (DbUpdateException)
    {
      return Result.Failure(SubscriptionErrors.ReceiptAlreadyLinkedToAnotherUser);
    }
  }

  /// <inheritdoc />
  public async Task<bool> HasProcessedWebhookEventAsync(
    SubscriptionProvider provider,
    string externalEventId,
    CancellationToken cancellationToken = default)
  {
    var providerValue = (int)provider;
    return await db.ProcessedWebhookEvents
      .AsNoTracking()
      .AnyAsync(
        e => e.Provider == providerValue && e.ExternalEventId == externalEventId,
        cancellationToken);
  }

  /// <inheritdoc />
  public async Task<Result<WebhookApplyStatus>> ApplyWebhookUpdateAsync(
    SubscriptionProvider provider,
    string externalEventId,
    string eventType,
    DateTimeOffset processedAtUtc,
    Func<CancellationToken, Task<Result<Subscription?>>> applyMutation,
    CancellationToken cancellationToken = default,
    Guid? userId = null)
  {
    var providerValue = (int)provider;

    await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

    var alreadyProcessed = await db.ProcessedWebhookEvents
      .AsNoTracking()
      .AnyAsync(
        e => e.Provider == providerValue && e.ExternalEventId == externalEventId,
        cancellationToken);

    if (alreadyProcessed)
    {
      await transaction.RollbackAsync(cancellationToken);
      return Result.Success(WebhookApplyStatus.Duplicate);
    }

    var mutationResult = await applyMutation(cancellationToken);
    if (mutationResult.IsFailure)
    {
      await transaction.RollbackAsync(cancellationToken);
      return Result.Failure<WebhookApplyStatus>(mutationResult.Error);
    }

    var resolvedUserId = mutationResult.Value?.UserId ?? userId;
    db.ProcessedWebhookEvents.Add(new ProcessedWebhookEventEntity
    {
      Provider = providerValue,
      ExternalEventId = externalEventId,
      EventType = eventType.Length > 128 ? eventType[..128] : eventType,
      ProcessedAtUtc = processedAtUtc.ToUniversalTime(),
      UserId = resolvedUserId
    });

    if (mutationResult.Value is { } updatedSubscription)
    {
      var existing = await db.Subscriptions
        .FirstOrDefaultAsync(s => s.Id == updatedSubscription.Id, cancellationToken);

      if (existing is null)
      {
        db.Subscriptions.Add(MapToEntity(updatedSubscription));
      }
      else
      {
        existing.PlanCode = updatedSubscription.PlanCode.Value;
        existing.Status = (int)updatedSubscription.Status;
        existing.CurrentPeriodEndUtc = updatedSubscription.CurrentPeriodEndUtc;
        existing.UpdatedAtUtc = updatedSubscription.UpdatedAtUtc;
      }
    }

    try
    {
      await db.SaveChangesAsync(cancellationToken);
      await transaction.CommitAsync(cancellationToken);
      return Result.Success(WebhookApplyStatus.Processed);
    }
    catch (DbUpdateException)
    {
      // Concorrência de entregas simultâneas do mesmo evento: se a chave já existe, trata como duplicado idempotente.
      await transaction.RollbackAsync(cancellationToken);
      db.ChangeTracker.Clear();

      var existsAfterConflict = await db.ProcessedWebhookEvents
        .AsNoTracking()
        .AnyAsync(
          e => e.Provider == providerValue && e.ExternalEventId == externalEventId,
          cancellationToken);

      return existsAfterConflict
        ? Result.Success(WebhookApplyStatus.Duplicate)
        : Result.Failure<WebhookApplyStatus>(SubscriptionErrors.InvalidStateTransition);
    }
  }

  /// <inheritdoc />
  public async Task<IReadOnlyDictionary<Guid, Subscription>> GetLatestByUserIdsAsync(
    IReadOnlyCollection<Guid> userIds,
    CancellationToken cancellationToken = default)
  {
    if (userIds.Count == 0)
    {
      return new Dictionary<Guid, Subscription>();
    }

    var rows = await db.Subscriptions
      .AsNoTracking()
      .Where(s => userIds.Contains(s.UserId))
      .ToListAsync(cancellationToken);

    return rows
      .GroupBy(s => s.UserId)
      .ToDictionary(
        g => g.Key,
        g => MapToDomain(g
          .OrderByDescending(s => s.UpdatedAtUtc)
          .ThenByDescending(s => s.CurrentPeriodEndUtc)
          .First()));
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<Guid>> FindUserIdsByLatestFilterAsync(
    SubscriptionStatus? status,
    SubscriptionProvider? provider,
    CancellationToken cancellationToken = default)
  {
    var rows = await db.Subscriptions
      .AsNoTracking()
      .Select(s => new { s.UserId, s.Status, s.Provider, s.UpdatedAtUtc, s.CurrentPeriodEndUtc })
      .ToListAsync(cancellationToken);

    var matched = new List<Guid>();
    foreach (var group in rows.GroupBy(r => r.UserId))
    {
      var latest = group
        .OrderByDescending(r => r.UpdatedAtUtc)
        .ThenByDescending(r => r.CurrentPeriodEndUtc)
        .First();

      if (status.HasValue && latest.Status != (int)status.Value)
      {
        continue;
      }

      if (provider.HasValue && latest.Provider != (int)provider.Value)
      {
        continue;
      }

      matched.Add(group.Key);
    }

    return matched;
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<Guid>> ListAllUserIdsWithSubscriptionAsync(
    CancellationToken cancellationToken = default) =>
    await db.Subscriptions
      .AsNoTracking()
      .Select(s => s.UserId)
      .Distinct()
      .ToListAsync(cancellationToken);

  /// <inheritdoc />
  public async Task<IReadOnlyList<ProcessedWebhookRecord>> ListRecentWebhooksByUserIdAsync(
    Guid userId,
    int limit,
    CancellationToken cancellationToken = default)
  {
    var entities = await db.ProcessedWebhookEvents
      .AsNoTracking()
      .Where(e => e.UserId == userId)
      .OrderByDescending(e => e.ProcessedAtUtc)
      .Take(limit)
      .ToListAsync(cancellationToken);

    return entities
      .Select(e => new ProcessedWebhookRecord(
        (SubscriptionProvider)e.Provider,
        e.ExternalEventId,
        e.EventType,
        e.ProcessedAtUtc,
        e.UserId))
      .ToList();
  }

  private static Subscription MapToDomain(SubscriptionEntity entity) =>
    Subscription.Rehydrate(
      entity.Id,
      entity.UserId,
      PlanCode.Create(entity.PlanCode).Value,
      (SubscriptionStatus)entity.Status,
      (SubscriptionProvider)entity.Provider,
      ExternalSubscriptionId.Create(entity.ExternalSubscriptionId).Value,
      entity.CurrentPeriodEndUtc,
      entity.CreatedAtUtc,
      entity.UpdatedAtUtc);

  private static SubscriptionEntity MapToEntity(Subscription subscription) =>
    new()
    {
      Id = subscription.Id,
      UserId = subscription.UserId,
      PlanCode = subscription.PlanCode.Value,
      Status = (int)subscription.Status,
      Provider = (int)subscription.Provider,
      ExternalSubscriptionId = subscription.ExternalSubscriptionId.Value,
      CurrentPeriodEndUtc = subscription.CurrentPeriodEndUtc,
      CreatedAtUtc = subscription.CreatedAtUtc,
      UpdatedAtUtc = subscription.UpdatedAtUtc
    };
}
