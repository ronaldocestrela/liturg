using Liturg.Modules.Bible.Domain;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Bible.Infrastructure.Persistence;

/// <summary>
/// Contexto Entity Framework Core dedicado ao schema <c>bible</c> no SQL Server (ADR-0052).
/// </summary>
public sealed class BibleDbContext(DbContextOptions<BibleDbContext> options) : DbContext(options)
{
  /// <summary>
  /// Catálogo persistido dos 73 livros canônicos da Bíblia Católica.
  /// </summary>
  public DbSet<BibleBookEntity> Books => Set<BibleBookEntity>();

  /// <summary>
  /// Capítulos canônicos da Bíblia Católica com versículos persistidos em <c>VersesJson</c>.
  /// </summary>
  public DbSet<BibleChapterEntity> Chapters => Set<BibleChapterEntity>();

  /// <inheritdoc />
  protected override void OnModelCreating(ModelBuilder modelBuilder)
  {
    modelBuilder.HasDefaultSchema(BibleModule.SchemaName);
    modelBuilder.ApplyConfigurationsFromAssembly(typeof(BibleDbContext).Assembly);
  }
}
