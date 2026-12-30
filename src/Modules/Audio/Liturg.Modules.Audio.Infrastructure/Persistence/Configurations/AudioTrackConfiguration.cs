using Liturg.Modules.Audio.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Liturg.Modules.Audio.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento relacional da entidade <see cref="AudioTrack"/> na tabela <c>audio.AudioTracks</c>.
/// </summary>
public sealed class AudioTrackConfiguration : IEntityTypeConfiguration<AudioTrack>
{
  /// <inheritdoc />
  public void Configure(EntityTypeBuilder<AudioTrack> builder)
  {
    builder.ToTable("AudioTracks");
    builder.HasKey(x => x.Id);

    builder.Property(x => x.Scope)
      .HasConversion<string>()
      .HasMaxLength(32)
      .IsRequired();

    builder.Property(x => x.ResourceKey)
      .HasMaxLength(160)
      .IsRequired();

    builder.Property(x => x.ContentHash)
      .HasMaxLength(64)
      .IsFixedLength()
      .IsUnicode(false)
      .IsRequired();

    builder.Property(x => x.VoiceId)
      .HasMaxLength(80)
      .IsRequired();

    builder.Property(x => x.ModelId)
      .HasMaxLength(80)
      .IsRequired();

    builder.Property(x => x.NormalizerVersion)
      .HasMaxLength(24)
      .IsRequired();

    builder.Property(x => x.ObjectKey)
      .HasMaxLength(320)
      .IsRequired();

    builder.Property(x => x.MimeType)
      .HasMaxLength(64)
      .IsRequired();

    builder.Property(x => x.DurationSeconds);
    builder.Property(x => x.FileSizeBytes).IsRequired();
    builder.Property(x => x.CharacterCount).IsRequired();

    builder.Property(x => x.Status)
      .HasConversion<string>()
      .HasMaxLength(24)
      .IsRequired();

    builder.Property(x => x.ErrorMessage)
      .HasMaxLength(512);

    builder.Property(x => x.CreatedAtUtc).IsRequired();
    builder.Property(x => x.LastAccessedAtUtc).IsRequired();

    builder.Ignore(x => x.CacheKey);

    builder.HasIndex(x => new
      {
        x.ResourceKey,
        x.ContentHash,
        x.VoiceId,
        x.ModelId,
        x.NormalizerVersion
      })
      .IsUnique()
      .HasDatabaseName("UX_AudioTracks_DeterministicCacheKey");

    builder.HasIndex(x => new { x.ResourceKey, x.Status })
      .HasDatabaseName("IX_AudioTracks_ResourceKey_Status");
  }
}
