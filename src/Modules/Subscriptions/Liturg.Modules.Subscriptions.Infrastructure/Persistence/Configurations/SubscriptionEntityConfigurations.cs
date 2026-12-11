using Liturg.Modules.Subscriptions.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Liturg.Modules.Subscriptions.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuração EF Core da tabela <c>subscriptions.Subscriptions</c>.
/// </summary>
public sealed class SubscriptionEntityConfiguration : IEntityTypeConfiguration<SubscriptionEntity>
{
  /// <inheritdoc />
  public void Configure(EntityTypeBuilder<SubscriptionEntity> builder)
  {
    builder.ToTable("Subscriptions");
    builder.HasKey(e => e.Id);

    builder.Property(e => e.PlanCode)
      .HasMaxLength(PlanCode.MaxLength)
      .IsRequired();

    builder.Property(e => e.ExternalSubscriptionId)
      .HasMaxLength(ExternalSubscriptionId.MaxLength)
      .IsRequired();

    builder.HasIndex(e => new { e.Provider, e.ExternalSubscriptionId })
      .IsUnique();

    builder.HasIndex(e => new { e.UserId, e.UpdatedAtUtc });
  }
}

/// <summary>
/// Configuração EF Core da tabela <c>subscriptions.ProcessedWebhookEvents</c>.
/// </summary>
public sealed class ProcessedWebhookEventEntityConfiguration : IEntityTypeConfiguration<ProcessedWebhookEventEntity>
{
  /// <inheritdoc />
  public void Configure(EntityTypeBuilder<ProcessedWebhookEventEntity> builder)
  {
    builder.ToTable("ProcessedWebhookEvents");
    builder.HasKey(e => new { e.Provider, e.ExternalEventId });

    builder.Property(e => e.ExternalEventId)
      .HasMaxLength(200)
      .IsRequired();

    builder.Property(e => e.EventType)
      .HasMaxLength(128)
      .IsRequired();

    builder.HasIndex(e => new { e.UserId, e.ProcessedAtUtc })
      .HasDatabaseName("IX_ProcessedWebhookEvents_UserId_ProcessedAtUtc");
  }
}

/// <summary>
/// Configuração EF Core da tabela <c>subscriptions.BillingCustomers</c> (ADR-0049).
/// </summary>
public sealed class BillingCustomerEntityConfiguration : IEntityTypeConfiguration<BillingCustomerEntity>
{
  /// <inheritdoc />
  public void Configure(EntityTypeBuilder<BillingCustomerEntity> builder)
  {
    builder.ToTable("BillingCustomers");
    builder.HasKey(e => e.Id);

    builder.Property(e => e.ExternalCustomerId)
      .HasMaxLength(ExternalCustomerId.MaxLength)
      .IsRequired();

    builder.HasIndex(e => new { e.UserId, e.Provider })
      .IsUnique()
      .HasDatabaseName("IX_BillingCustomers_UserId_Provider");

    builder.HasIndex(e => new { e.Provider, e.ExternalCustomerId })
      .IsUnique()
      .HasDatabaseName("IX_BillingCustomers_Provider_ExternalCustomerId");
  }
}
