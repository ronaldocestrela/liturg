using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Audio.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Audio.Infrastructure.Persistence;

/// <summary>
/// Contexto Entity Framework Core dedicado ao schema <c>audio</c> no SQL Server (ADR-0055 e ADR-0056).
/// </summary>
public sealed class AudioDbContext(DbContextOptions<AudioDbContext> options) : DbContext(options)
{
  /// <summary>
  /// Catálogo global persistido de faixas de áudio MP3 armazenadas no MinIO.
  /// </summary>
  public DbSet<AudioTrack> AudioTracks => Set<AudioTrack>();

  /// <summary>
  /// Ledger append-only de eventos de uso, cache hit e custo estimado de síntese TTS.
  /// </summary>
  public DbSet<TtsUsageEvent> TtsUsageEvents => Set<TtsUsageEvent>();

  /// <inheritdoc />
  protected override void OnModelCreating(ModelBuilder modelBuilder)
  {
    modelBuilder.HasDefaultSchema(AudioModule.SchemaName);
    modelBuilder.ApplyConfigurationsFromAssembly(typeof(AudioDbContext).Assembly);
  }
}
