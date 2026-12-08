using Liturg.Modules.Assistant.Domain;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Assistant.Infrastructure.Persistence;

/// <summary>
/// Contexto Entity Framework Core dedicado ao schema <c>assistant</c> no SQL Server 2025.
/// </summary>
public sealed class AssistantDbContext(DbContextOptions<AssistantDbContext> options) : DbContext(options)
{
  /// <summary>
  /// Trechos vetorizados da Bíblia Católica e do Catecismo da Igreja Católica.
  /// </summary>
  public DbSet<KnowledgeChunkEntity> KnowledgeChunks => Set<KnowledgeChunkEntity>();

  /// <summary>
  /// Sessões conversacionais dos assinantes com o Assistente.
  /// </summary>
  public DbSet<ChatSessionEntity> ChatSessions => Set<ChatSessionEntity>();

  /// <summary>
  /// Mensagens individuais e citações persistidas nas sessões do Assistente.
  /// </summary>
  public DbSet<ChatMessageEntity> ChatMessages => Set<ChatMessageEntity>();

  /// <inheritdoc />
  protected override void OnModelCreating(ModelBuilder modelBuilder)
  {
    modelBuilder.HasDefaultSchema(AssistantModule.SchemaName);
    modelBuilder.ApplyConfigurationsFromAssembly(typeof(AssistantDbContext).Assembly);
  }
}
