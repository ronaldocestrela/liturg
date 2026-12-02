using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Rosary.Infrastructure.Persistence;

/// <summary>
/// Contexto EF do módulo Rosary (schema <c>rosary</c>, sem catálogo no banco).
/// </summary>
public sealed class RosaryDbContext(DbContextOptions<RosaryDbContext> options) : DbContext(options)
{
  /// <summary>
  /// Tabela mínima para garantir o schema.
  /// </summary>
  public DbSet<RosarySchemaVersion> SchemaVersions => Set<RosarySchemaVersion>();

  /// <inheritdoc />
  protected override void OnModelCreating(ModelBuilder modelBuilder)
  {
    modelBuilder.HasDefaultSchema("rosary");

    modelBuilder.Entity<RosarySchemaVersion>(entity =>
    {
      entity.ToTable("SchemaVersion");
      entity.HasKey(e => e.Id);
      entity.HasData(new RosarySchemaVersion { Id = 1 });
    });
  }
}