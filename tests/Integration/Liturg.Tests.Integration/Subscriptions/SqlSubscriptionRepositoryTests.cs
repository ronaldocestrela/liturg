using Liturg.Modules.Subscriptions.Domain;
using Liturg.Modules.Subscriptions.Infrastructure.Persistence;
using Liturg.SharedKernel;
using Liturg.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Tests.Integration.Subscriptions;

/// <summary>
/// Valida a persistência real de assinaturas e idempotência de webhooks no schema <c>subscriptions</c> do SQL Server.
/// </summary>
[Collection(nameof(SqlIntegrationCollection))]
public sealed class SqlSubscriptionRepositoryTests(SqlServerFixture sql)
{
  [Fact]
  public async Task Upsert_and_idempotent_webhook_update_persist_in_subscriptions_schema()
  {
    var options = new DbContextOptionsBuilder<SubscriptionsDbContext>()
      .UseSqlServer(sql.ConnectionString)
      .Options;

    await using var db = new SubscriptionsDbContext(options);
    await db.Database.MigrateAsync();

    var repository = new SqlSubscriptionRepository(db);
    var userId = Guid.NewGuid();
    var now = DateTimeOffset.UtcNow;
    var extId = ExternalSubscriptionId.Create($"sub_sql_{Guid.NewGuid():N}").Value;

    var created = Subscription.Create(
      userId,
      PlanCode.Create("liturg_mensal").Value,
      SubscriptionStatus.Active,
      SubscriptionProvider.Stripe,
      extId,
      SubscriptionPeriod.Create(now.AddDays(30)).Value,
      now).Value;

    var upsert = await repository.UpsertAsync(created);
    Assert.True(upsert.IsSuccess);

    var loaded = await repository.GetLatestByUserIdAsync(userId);
    Assert.NotNull(loaded);
    Assert.Equal(created.Id, loaded!.Id);
    Assert.Equal("liturg_mensal", loaded.PlanCode.Value);

    var eventId = $"evt_sql_{Guid.NewGuid():N}";
    var firstWebhook = await repository.ApplyWebhookUpdateAsync(
      SubscriptionProvider.Stripe,
      eventId,
      "charge.refunded",
      now.AddMinutes(1),
      async ct =>
      {
        var current = await repository.GetByExternalIdAsync(SubscriptionProvider.Stripe, extId, ct);
        Assert.NotNull(current);
        var revoke = current!.Revoke(now.AddMinutes(1));
        Assert.True(revoke.IsSuccess);
        return Result.Success<Subscription?>(current);
      });

    Assert.True(firstWebhook.IsSuccess);
    Assert.Equal(WebhookApplyStatus.Processed, firstWebhook.Value);

    var afterRevoke = await repository.GetLatestByUserIdAsync(userId);
    Assert.NotNull(afterRevoke);
    Assert.Equal(SubscriptionStatus.Revoked, afterRevoke!.Status);
    Assert.False(afterRevoke.HasActiveAccessAt(now.AddMinutes(2)));

    // Reenvio do mesmo eventId deve ser ignorado de forma idempotente.
    var duplicateWebhook = await repository.ApplyWebhookUpdateAsync(
      SubscriptionProvider.Stripe,
      eventId,
      "charge.refunded",
      now.AddMinutes(3),
      _ => throw new InvalidOperationException("Mutação não deve ser executada para evento duplicado."));

    Assert.True(duplicateWebhook.IsSuccess);
    Assert.Equal(WebhookApplyStatus.Duplicate, duplicateWebhook.Value);
  }
}
