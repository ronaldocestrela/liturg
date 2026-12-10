using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Subscriptions.Infrastructure.Persistence;

/// <summary>
/// Repositório SQL Server do agregado <see cref="BillingCustomer"/> apoiado por <see cref="SubscriptionsDbContext"/> (ADR-0049).
/// </summary>
public sealed class SqlBillingCustomerRepository(SubscriptionsDbContext db) : IBillingCustomerRepository
{
  /// <inheritdoc />
  public async Task<BillingCustomer?> GetByUserAsync(
    Guid userId,
    SubscriptionProvider provider,
    CancellationToken cancellationToken = default)
  {
    var providerValue = (int)provider;
    var entity = await db.BillingCustomers
      .AsNoTracking()
      .FirstOrDefaultAsync(
        c => c.UserId == userId && c.Provider == providerValue,
        cancellationToken);

    return entity is null ? null : MapToDomain(entity);
  }

  /// <inheritdoc />
  public async Task<BillingCustomer?> GetByExternalCustomerIdAsync(
    SubscriptionProvider provider,
    ExternalCustomerId externalCustomerId,
    CancellationToken cancellationToken = default)
  {
    var providerValue = (int)provider;
    var externalIdValue = externalCustomerId.Value;

    var entity = await db.BillingCustomers
      .AsNoTracking()
      .FirstOrDefaultAsync(
        c => c.Provider == providerValue && c.ExternalCustomerId == externalIdValue,
        cancellationToken);

    return entity is null ? null : MapToDomain(entity);
  }

  /// <inheritdoc />
  public async Task<Result> UpsertAsync(
    BillingCustomer customer,
    CancellationToken cancellationToken = default)
  {
    var existing = await db.BillingCustomers
      .FirstOrDefaultAsync(c => c.Id == customer.Id, cancellationToken);

    if (existing is null)
    {
      db.BillingCustomers.Add(MapToEntity(customer));
    }
    else
    {
      existing.ExternalCustomerId = customer.ExternalCustomerId.Value;
      existing.UpdatedAtUtc = customer.UpdatedAtUtc;
    }

    try
    {
      await db.SaveChangesAsync(cancellationToken);
      return Result.Success();
    }
    catch (DbUpdateException)
    {
      db.ChangeTracker.Clear();
      return Result.Failure(SubscriptionErrors.BillingCustomerConflict);
    }
  }

  private static BillingCustomer MapToDomain(BillingCustomerEntity entity) =>
    BillingCustomer.Rehydrate(
      entity.Id,
      entity.UserId,
      (SubscriptionProvider)entity.Provider,
      ExternalCustomerId.Create(entity.ExternalCustomerId).Value,
      entity.CreatedAtUtc,
      entity.UpdatedAtUtc);

  private static BillingCustomerEntity MapToEntity(BillingCustomer customer) =>
    new()
    {
      Id = customer.Id,
      UserId = customer.UserId,
      Provider = (int)customer.Provider,
      ExternalCustomerId = customer.ExternalCustomerId.Value,
      CreatedAtUtc = customer.CreatedAtUtc,
      UpdatedAtUtc = customer.UpdatedAtUtc
    };
}
