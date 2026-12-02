using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Liturgy.Infrastructure.Persistence;

/// <summary>
/// Contexto EF do módulo Liturgy (schema <c>liturgy</c>).
/// </summary>
public sealed class LiturgyDbContext(DbContextOptions<LiturgyDbContext> options) : DbContext(options)
{
  /// <summary>
  /// Cache de liturgia já resolvida por data.
  /// </summary>
  public DbSet<LiturgyDayCacheEntry> DayCache => Set<LiturgyDayCacheEntry>();

  /// <inheritdoc />
  protected override void OnModelCreating(ModelBuilder modelBuilder)
  {
    modelBuilder.HasDefaultSchema("liturgy");

    modelBuilder.Entity<LiturgyDayCacheEntry>(entity =>
    {
      entity.ToTable("DayCache");
      entity.HasKey(e => e.DateKey);
      entity.Property(e => e.DateKey).HasMaxLength(10);
      entity.Property(e => e.PayloadJson).HasColumnType("nvarchar(max)");
    });
  }
}