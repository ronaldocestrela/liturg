using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Liturg.Modules.Bible.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuração Fluent API da tabela <c>bible.BibleChapterCompletions</c> com chave única composta <c>(CycleId, CanonicalChapterIndex)</c>.
/// </summary>
public sealed class BibleChapterCompletionEntityConfiguration : IEntityTypeConfiguration<BibleChapterCompletionEntity>
{
  /// <inheritdoc />
  public void Configure(EntityTypeBuilder<BibleChapterCompletionEntity> builder)
  {
    builder.ToTable("BibleChapterCompletions");

    builder.HasKey(e => new { e.CycleId, e.CanonicalChapterIndex });

    builder.Property(e => e.CompletedOnDate).IsRequired();
    builder.Property(e => e.CompletedAtUtc).IsRequired();

    builder.HasOne<BibleChapterEntity>()
      .WithMany()
      .HasForeignKey(e => e.CanonicalChapterIndex)
      .HasPrincipalKey(c => c.CanonicalIndex)
      .OnDelete(DeleteBehavior.Restrict);

    builder.HasIndex(e => new { e.CycleId, e.CompletedOnDate })
      .HasDatabaseName("IX_BibleChapterCompletions_CycleId_CompletedOnDate");
  }
}
