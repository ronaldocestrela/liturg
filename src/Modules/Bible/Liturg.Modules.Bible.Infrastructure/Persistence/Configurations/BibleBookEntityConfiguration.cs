using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Liturg.Modules.Bible.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuração Fluent API da tabela <c>bible.BibleBooks</c>.
/// </summary>
public sealed class BibleBookEntityConfiguration : IEntityTypeConfiguration<BibleBookEntity>
{
  /// <inheritdoc />
  public void Configure(EntityTypeBuilder<BibleBookEntity> builder)
  {
    builder.ToTable("BibleBooks");

    builder.HasKey(e => e.Order);
    builder.Property(e => e.Order).ValueGeneratedNever();

    builder.Property(e => e.Abbreviation).HasMaxLength(16).IsRequired();
    builder.Property(e => e.CanonicalName).HasMaxLength(64).IsRequired();
    builder.Property(e => e.Testament)
      .HasConversion<string>()
      .HasMaxLength(32)
      .IsRequired();
    builder.Property(e => e.IsDeuterocanonical).IsRequired();
    builder.Property(e => e.ChapterCount).IsRequired();
    builder.Property(e => e.VerseCount).IsRequired();
    builder.Property(e => e.UpdatedAtUtc).IsRequired();

    builder.HasIndex(e => e.Abbreviation)
      .IsUnique()
      .HasDatabaseName("IX_BibleBooks_Abbreviation");
  }
}
