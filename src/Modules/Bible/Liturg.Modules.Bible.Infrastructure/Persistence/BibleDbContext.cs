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

  /// <summary>
  /// Ciclos do Desafio de Leitura da Bíblia em 1 Ano por usuário autenticado.
  /// </summary>
  public DbSet<BibleChallengeCycleEntity> ChallengeCycles => Set<BibleChallengeCycleEntity>();

  /// <summary>
  /// Dias alocados nos cronogramas dos ciclos do desafio bíblico.
  /// </summary>
  public DbSet<BibleChallengeScheduleDayEntity> ChallengeScheduleDays => Set<BibleChallengeScheduleDayEntity>();

  /// <summary>
  /// Conclusões individuais de capítulos registradas nos ciclos do desafio bíblico.
  /// </summary>
  public DbSet<BibleChapterCompletionEntity> ChallengeCompletions => Set<BibleChapterCompletionEntity>();

  /// <inheritdoc />
  protected override void OnModelCreating(ModelBuilder modelBuilder)
  {
    modelBuilder.HasDefaultSchema(BibleModule.SchemaName);
    modelBuilder.ApplyConfigurationsFromAssembly(typeof(BibleDbContext).Assembly);
  }
}
