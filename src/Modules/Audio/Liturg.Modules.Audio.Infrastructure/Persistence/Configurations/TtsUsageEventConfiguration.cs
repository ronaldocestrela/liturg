using Liturg.Modules.Audio.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Liturg.Modules.Audio.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento relacional da entidade <see cref="TtsUsageEvent"/> na tabela <c>audio.TtsUsageEvents</c>.
/// </summary>
public sealed class TtsUsageEventConfiguration : IEntityTypeConfiguration<TtsUsageEvent>
{
  /// <inheritdoc />
  public void Configure(EntityTypeBuilder<TtsUsageEvent> builder)
  {
    builder.ToTable("TtsUsageEvents");
    builder.HasKey(x => x.Id);

    builder.Property(x => x.UserId);

    builder.Property(x => x.TriggerSource)
      .HasConversion<string>()
      .HasMaxLength(32)
      .IsRequired();

    builder.Property(x => x.ResourceKey)
      .HasMaxLength(160)
      .IsRequired();

    builder.Property(x => x.Provider)
      .HasMaxLength(40)
      .IsRequired();

    builder.Property(x => x.ModelId)
      .HasMaxLength(80)
      .IsRequired();

    builder.Property(x => x.VoiceId)
      .HasMaxLength(80)
      .IsRequired();

    builder.Property(x => x.CharacterCount).IsRequired();

    builder.Property(x => x.EstimatedCostUsd)
      .HasPrecision(18, 6)
      .IsRequired();

    builder.Property(x => x.CacheHit).IsRequired();
    builder.Property(x => x.CreatedAtUtc).IsRequired();

    builder.HasIndex(x => x.CreatedAtUtc)
      .HasDatabaseName("IX_TtsUsageEvents_CreatedAtUtc");

    builder.HasIndex(x => new { x.UserId, x.TriggerSource, x.CacheHit, x.CreatedAtUtc })
      .HasDatabaseName("IX_TtsUsageEvents_User_Trigger_CacheHit_CreatedAtUtc");
  }
}
