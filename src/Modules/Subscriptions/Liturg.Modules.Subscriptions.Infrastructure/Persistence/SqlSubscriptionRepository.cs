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
  public async Task<Result<WebhookApplyStatus>> ApplyWebhookUpdateAsync(
    SubscriptionProvider provider,
    string externalEventId,
    string eventType,
    DateTimeOffset processedAtUtc,
    Func<CancellationToken, Task<Result<Subscription?>>> applyMutation,
    CancellationToken cancellationToken = default)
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

    db.ProcessedWebhookEvents.Add(new ProcessedWebhookEventEntity
    {
      Provider = providerValue,
      ExternalEventId = externalEventId,
      EventType = eventType.Length > 128 ? eventType[..128] : eventType,
      ProcessedAtUtc = processedAtUtc.ToUniversalTime()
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
