using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Liturg.Modules.Bible.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuração Fluent API da tabela <c>bible.BibleChallengeScheduleDays</c>.
/// </summary>
public sealed class BibleChallengeScheduleDayEntityConfiguration : IEntityTypeConfiguration<BibleChallengeScheduleDayEntity>
{
  /// <inheritdoc />
  public void Configure(EntityTypeBuilder<BibleChallengeScheduleDayEntity> builder)
  {
    builder.ToTable("BibleChallengeScheduleDays");

    builder.HasKey(e => new { e.CycleId, e.DayNumber });

    builder.Property(e => e.ScheduledDate).IsRequired();
    builder.Property(e => e.ChapterIndicesJson).HasColumnType("nvarchar(max)").IsRequired();
    builder.Property(e => e.TotalVerses).IsRequired();

    builder.HasIndex(e => new { e.CycleId, e.ScheduledDate })
      .HasDatabaseName("IX_BibleChallengeScheduleDays_CycleId_ScheduledDate");
  }
}
