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

  /// <summary>
  /// Ledger imutável (append-only) de eventos de consumo, custos, latência e desfechos de LLM (ADR-0043).
  /// </summary>
  public DbSet<LlmUsageEventEntity> LlmUsageEvents => Set<LlmUsageEventEntity>();

  /// <summary>
  /// Sobrescritas individuais de cotas de LLM aplicadas pelo Backoffice (ADR-0044).
  /// </summary>
  public DbSet<LlmQuotaOverrideEntity> LlmQuotaOverrides => Set<LlmQuotaOverrideEntity>();

  /// <inheritdoc />
  protected override void OnModelCreating(ModelBuilder modelBuilder)
  {
    modelBuilder.HasDefaultSchema(AssistantModule.SchemaName);
    modelBuilder.ApplyConfigurationsFromAssembly(typeof(AssistantDbContext).Assembly);
  }
}
