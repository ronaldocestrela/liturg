using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Liturg.Modules.Bible.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuração Fluent API da tabela <c>bible.BibleChapters</c> com coluna <c>VersesJson</c> (<c>nvarchar(max)</c>).
/// </summary>
public sealed class BibleChapterEntityConfiguration : IEntityTypeConfiguration<BibleChapterEntity>
{
  /// <inheritdoc />
  public void Configure(EntityTypeBuilder<BibleChapterEntity> builder)
  {
    builder.ToTable("BibleChapters");

    builder.HasKey(e => e.CanonicalIndex);
    builder.Property(e => e.CanonicalIndex).ValueGeneratedNever();

    builder.Property(e => e.BookOrder).IsRequired();
    builder.Property(e => e.BookAbbreviation).HasMaxLength(16).IsRequired();
    builder.Property(e => e.BookName).HasMaxLength(64).IsRequired();
    builder.Property(e => e.ChapterNumber).IsRequired();
    builder.Property(e => e.VerseCount).IsRequired();
    builder.Property(e => e.CorpusVersion).HasMaxLength(64).IsRequired();
    builder.Property(e => e.TranslationName).HasMaxLength(128).IsRequired();
    builder.Property(e => e.ContentHash).HasMaxLength(64).IsRequired();
    builder.Property(e => e.VersesJson).HasColumnType("nvarchar(max)").IsRequired();
    builder.Property(e => e.UpdatedAtUtc).IsRequired();

    builder.HasOne<BibleBookEntity>()
      .WithMany()
      .HasForeignKey(e => e.BookOrder)
      .HasPrincipalKey(b => b.Order)
      .OnDelete(DeleteBehavior.Restrict);

    builder.HasIndex(e => new { e.BookOrder, e.ChapterNumber })
      .IsUnique()
      .HasDatabaseName("IX_BibleChapters_BookOrder_ChapterNumber");

    builder.HasIndex(e => new { e.BookAbbreviation, e.ChapterNumber })
      .IsUnique()
      .HasDatabaseName("IX_BibleChapters_BookAbbreviation_ChapterNumber");
  }
}
