using Liturg.Modules.Assistant.Domain.Chat;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Liturg.Modules.Assistant.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuração EF Core da tabela <c>assistant.LlmQuotaOverrides</c> (ADR-0044).
/// </summary>
public sealed class LlmQuotaOverrideEntityConfiguration : IEntityTypeConfiguration<LlmQuotaOverrideEntity>
{
  /// <inheritdoc />
  public void Configure(EntityTypeBuilder<LlmQuotaOverrideEntity> builder)
  {
    builder.ToTable("LlmQuotaOverrides");
    builder.HasKey(e => e.UserId);

    builder.Property(e => e.Reason)
      .HasMaxLength(LlmQuotaOverride.MaxReasonLength)
      .IsRequired();

    builder.HasIndex(e => e.ExpiresAtUtc)
      .HasDatabaseName("IX_LlmQuotaOverrides_ExpiresAtUtc");
  }
}
