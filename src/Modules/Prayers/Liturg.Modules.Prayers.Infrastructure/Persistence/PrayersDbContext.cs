using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Prayers.Infrastructure.Persistence;

/// <summary>
/// Contexto EF do módulo Prayers (schema <c>prayers</c>, sem catálogo no banco).
/// </summary>
public sealed class PrayersDbContext(DbContextOptions<PrayersDbContext> options) : DbContext(options)
{
  /// <summary>
  /// Tabela mínima para garantir o schema.
  /// </summary>
  public DbSet<PrayersSchemaVersion> SchemaVersions => Set<PrayersSchemaVersion>();

  /// <inheritdoc />
  protected override void OnModelCreating(ModelBuilder modelBuilder)
  {
    modelBuilder.HasDefaultSchema("prayers");

    modelBuilder.Entity<PrayersSchemaVersion>(entity =>
    {
      entity.ToTable("SchemaVersion");
      entity.HasKey(e => e.Id);
      entity.HasData(new PrayersSchemaVersion { Id = 1 });
    });
  }
}