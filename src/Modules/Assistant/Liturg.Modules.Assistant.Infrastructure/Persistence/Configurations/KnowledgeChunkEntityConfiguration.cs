using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Liturg.Modules.Assistant.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuração Fluent API da tabela <c>assistant.KnowledgeChunks</c> com tipo nativo <c>VECTOR(1536)</c> (ADR-0033).
/// </summary>
public sealed class KnowledgeChunkEntityConfiguration : IEntityTypeConfiguration<KnowledgeChunkEntity>
{
  /// <inheritdoc />
  public void Configure(EntityTypeBuilder<KnowledgeChunkEntity> builder)
  {
    builder.ToTable("KnowledgeChunks");

    builder.HasKey(e => e.Id);

    builder.Property(e => e.SourceType).HasMaxLength(16).IsRequired();
    builder.Property(e => e.ChunkKey).HasMaxLength(128).IsRequired();
    builder.Property(e => e.CorpusVersion).HasMaxLength(64).IsRequired();
    builder.Property(e => e.CanonicalReference).HasMaxLength(128).IsRequired();
    builder.Property(e => e.Content).IsRequired();
    builder.Property(e => e.NormalizedContent).IsRequired();
    builder.Property(e => e.ContentHash).HasMaxLength(64).IsRequired();
    builder.Property(e => e.EmbeddingModel).HasMaxLength(128).IsRequired();
    builder.Property(e => e.Embedding).HasColumnType("vector(1536)").IsRequired();

    builder.Property(e => e.PartTitle).HasMaxLength(256);
    builder.Property(e => e.SectionTitle).HasMaxLength(256);
    builder.Property(e => e.ChapterTitle).HasMaxLength(256);
    builder.Property(e => e.ArticleTitle).HasMaxLength(256);

    builder.Property(e => e.Testament).HasMaxLength(32);
    builder.Property(e => e.BookName).HasMaxLength(64);
    builder.Property(e => e.BookAbbreviation).HasMaxLength(16);

    builder.Property(e => e.UpdatedAtUtc).IsRequired();

    builder.HasIndex(e => new { e.SourceType, e.CorpusVersion, e.ChunkKey })
      .IsUnique()
      .HasDatabaseName("IX_KnowledgeChunks_UniqueKey");

    builder.HasIndex(e => new { e.SourceType, e.ParagraphNumber })
      .HasDatabaseName("IX_KnowledgeChunks_CatechismLookup");

    builder.HasIndex(e => new { e.SourceType, e.BookAbbreviation, e.Chapter, e.VerseStart, e.VerseEnd })
      .HasDatabaseName("IX_KnowledgeChunks_BibleLookup");

    builder.HasIndex(e => new { e.EmbeddingModel, e.SourceType, e.CorpusVersion })
      .HasDatabaseName("IX_KnowledgeChunks_EmbeddingModel");
  }
}
