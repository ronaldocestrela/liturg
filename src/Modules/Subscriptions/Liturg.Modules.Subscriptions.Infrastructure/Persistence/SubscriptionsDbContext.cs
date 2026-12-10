using Liturg.Modules.Subscriptions.Domain;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Subscriptions.Infrastructure.Persistence;

/// <summary>
/// Contexto Entity Framework Core dedicado ao schema <c>subscriptions</c> no SQL Server.
/// </summary>
public sealed class SubscriptionsDbContext(DbContextOptions<SubscriptionsDbContext> options) : DbContext(options)
{
  /// <summary>
  /// Assinaturas persistidas dos usuários.
  /// </summary>
  public DbSet<SubscriptionEntity> Subscriptions => Set<SubscriptionEntity>();

  /// <summary>
  /// Histórico de eventos de webhook processados para deduplicação idempotente.
  /// </summary>
  public DbSet<ProcessedWebhookEventEntity> ProcessedWebhookEvents => Set<ProcessedWebhookEventEntity>();

  /// <summary>
  /// Vínculos persistidos entre contas LITURG e clientes de cobrança em provedores externos (ADR-0049).
  /// </summary>
  public DbSet<BillingCustomerEntity> BillingCustomers => Set<BillingCustomerEntity>();

  /// <inheritdoc />
  protected override void OnModelCreating(ModelBuilder modelBuilder)
  {
    modelBuilder.HasDefaultSchema(SubscriptionsModule.SchemaName);
    modelBuilder.ApplyConfigurationsFromAssembly(typeof(SubscriptionsDbContext).Assembly);
  }
}
