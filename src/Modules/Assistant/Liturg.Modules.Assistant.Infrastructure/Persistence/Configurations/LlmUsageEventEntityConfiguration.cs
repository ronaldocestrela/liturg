using Liturg.Modules.Assistant.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Liturg.Modules.Assistant.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento Fluent API da tabela append-only <c>assistant.LlmUsageEvents</c> (ADR-0043).
/// </summary>
public sealed class LlmUsageEventEntityConfiguration : IEntityTypeConfiguration<LlmUsageEventEntity>
{
  /// <inheritdoc />
  public void Configure(EntityTypeBuilder<LlmUsageEventEntity> builder)
  {
    builder.ToTable("LlmUsageEvents", AssistantModule.SchemaName);
    builder.HasKey(x => x.Id);

    builder.Property(x => x.OccurredAtUtc).IsRequired();
    builder.Property(x => x.UserId).IsRequired();
    builder.Property(x => x.SessionId);

    builder.Property(x => x.Provider).HasMaxLength(64);
    builder.Property(x => x.ChatModel).HasMaxLength(128);
    builder.Property(x => x.EmbeddingModel).HasMaxLength(128);

    builder.Property(x => x.InputTokens).IsRequired();
    builder.Property(x => x.OutputTokens).IsRequired();
    builder.Property(x => x.EmbeddingTokens).IsRequired();
    builder.Property(x => x.TotalTokens).IsRequired();
    builder.Property(x => x.EstimatedCostUsd).HasPrecision(18, 6).IsRequired();

    builder.Property(x => x.RetrievalMs).IsRequired();
    builder.Property(x => x.TtftMs);
    builder.Property(x => x.TotalMs).IsRequired();
    builder.Property(x => x.HitsCount).IsRequired();

    builder.Property(x => x.Outcome).HasMaxLength(32).IsRequired();
    builder.Property(x => x.AnomalyFlags).HasMaxLength(256);
    builder.Property(x => x.ErrorCode).HasMaxLength(128);

    // Índices SQL Server otimizados para apuração de cotas e consultas analíticas do Backoffice.
    builder.HasIndex(x => x.OccurredAtUtc)
      .HasDatabaseName("IX_LlmUsageEvents_OccurredAtUtc");

    builder.HasIndex(x => new { x.UserId, x.OccurredAtUtc })
      .HasDatabaseName("IX_LlmUsageEvents_UserId_OccurredAtUtc");

    builder.HasIndex(x => new { x.Outcome, x.OccurredAtUtc })
      .HasDatabaseName("IX_LlmUsageEvents_Outcome_OccurredAtUtc");
  }
}
