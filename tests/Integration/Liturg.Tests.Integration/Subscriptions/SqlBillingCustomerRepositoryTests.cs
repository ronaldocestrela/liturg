using Liturg.Modules.Subscriptions.Domain;
using Liturg.Modules.Subscriptions.Infrastructure.Persistence;
using Liturg.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Tests.Integration.Subscriptions;

/// <summary>
/// Valida persistência real e restrições de unicidade de <c>subscriptions.BillingCustomers</c> no SQL Server (ADR-0049).
/// </summary>
[Collection(nameof(SqlIntegrationCollection))]
public sealed class SqlBillingCustomerRepositoryTests(SqlServerFixture sql)
{
  [Fact]
  public async Task Upsert_lookup_and_unique_constraints_work_in_subscriptions_billing_customers()
  {
    var options = new DbContextOptionsBuilder<SubscriptionsDbContext>()
      .UseSqlServer(sql.ConnectionString)
      .Options;

    await using var db = new SubscriptionsDbContext(options);
    await db.Database.MigrateAsync();

    var repository = new SqlBillingCustomerRepository(db);
    var userA = Guid.NewGuid();
    var userB = Guid.NewGuid();
    var now = DateTimeOffset.UtcNow;
    var customerIdA = ExternalCustomerId.Create($"cus_sql_{Guid.NewGuid():N}").Value;
    var customerIdB = ExternalCustomerId.Create($"cus_sql_{Guid.NewGuid():N}").Value;

    var created = BillingCustomer.Create(userA, SubscriptionProvider.Stripe, customerIdA, now).Value;
    var upsertFirst = await repository.UpsertAsync(created);
    Assert.True(upsertFirst.IsSuccess);

    var byUser = await repository.GetByUserAsync(userA, SubscriptionProvider.Stripe);
    Assert.NotNull(byUser);
    Assert.Equal(created.Id, byUser!.Id);
    Assert.Equal(customerIdA, byUser.ExternalCustomerId);

    var byExternal = await repository.GetByExternalCustomerIdAsync(SubscriptionProvider.Stripe, customerIdA);
    Assert.NotNull(byExternal);
    Assert.Equal(userA, byExternal!.UserId);

    // Violação de unicidade (UserId, Provider): outro registro para o mesmo usuário e provedor deve retornar conflito.
    var duplicateUserProvider = BillingCustomer.Create(userA, SubscriptionProvider.Stripe, customerIdB, now.AddSeconds(1)).Value;
    var conflictUserProvider = await repository.UpsertAsync(duplicateUserProvider);
    Assert.True(conflictUserProvider.IsFailure);
    Assert.Equal(SubscriptionErrors.BillingCustomerConflict.Code, conflictUserProvider.Error.Code);

    // Violação de unicidade (Provider, ExternalCustomerId): outro usuário com o mesmo cus_... deve retornar conflito.
    var duplicateExternalId = BillingCustomer.Create(userB, SubscriptionProvider.Stripe, customerIdA, now.AddSeconds(2)).Value;
    var conflictExternalId = await repository.UpsertAsync(duplicateExternalId);
    Assert.True(conflictExternalId.IsFailure);
    Assert.Equal(SubscriptionErrors.BillingCustomerConflict.Code, conflictExternalId.Error.Code);

    // Atualização do mesmo agregado (mesmo Id) deve persistir o novo ExternalCustomerId.
    created.UpdateExternalCustomerId(customerIdB, now.AddSeconds(5));
    var updated = await repository.UpsertAsync(created);
    Assert.True(updated.IsSuccess);

    var reloaded = await repository.GetByUserAsync(userA, SubscriptionProvider.Stripe);
    Assert.NotNull(reloaded);
    Assert.Equal(customerIdB, reloaded!.ExternalCustomerId);
  }
}
