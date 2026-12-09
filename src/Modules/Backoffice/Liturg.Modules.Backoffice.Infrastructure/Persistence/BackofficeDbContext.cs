using Liturg.Modules.Backoffice.Domain;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Backoffice.Infrastructure.Persistence;

/// <summary>
/// Contexto EF Core do módulo Backoffice isolado no schema <c>backoffice</c> (ADR-0041 e ADR-0042).
/// </summary>
public sealed class BackofficeDbContext(DbContextOptions<BackofficeDbContext> options) : DbContext(options)
{
  /// <summary>
  /// Trilha imutável de auditoria administrativa.
  /// </summary>
  public DbSet<AdminAuditLogEntity> AdminAuditLogs => Set<AdminAuditLogEntity>();

  /// <summary>
  /// Refresh tokens administrativos segregados do app público.
  /// </summary>
  public DbSet<BackofficeRefreshTokenEntity> BackofficeRefreshTokens => Set<BackofficeRefreshTokenEntity>();

  /// <inheritdoc />
  protected override void OnModelCreating(ModelBuilder modelBuilder)
  {
    modelBuilder.HasDefaultSchema("backoffice");

    modelBuilder.Entity<AdminAuditLogEntity>(entity =>
    {
      entity.ToTable("AdminAuditLogs");
      entity.HasKey(e => e.Id);
      entity.HasIndex(e => e.OccurredAtUtc).HasDatabaseName("IX_AdminAuditLogs_OccurredAtUtc");
      entity.HasIndex(e => new { e.ActorUserId, e.OccurredAtUtc }).HasDatabaseName("IX_AdminAuditLogs_ActorUserId_OccurredAtUtc");
      entity.HasIndex(e => new { e.TargetType, e.TargetId, e.OccurredAtUtc }).HasDatabaseName("IX_AdminAuditLogs_Target_OccurredAtUtc");
      entity.HasIndex(e => new { e.Action, e.OccurredAtUtc }).HasDatabaseName("IX_AdminAuditLogs_Action_OccurredAtUtc");

      entity.Property(e => e.ActorEmail).HasMaxLength(AdminAuditLog.MaxActorEmailLength).IsRequired();
      entity.Property(e => e.Action).HasMaxLength(AdminAuditLog.MaxActionLength).IsRequired();
      entity.Property(e => e.TargetType).HasMaxLength(AdminAuditLog.MaxTargetTypeLength).IsRequired();
      entity.Property(e => e.TargetId).HasMaxLength(AdminAuditLog.MaxTargetIdLength).IsRequired();
      entity.Property(e => e.Reason).HasMaxLength(AdminAuditLog.MaxReasonLength).IsRequired();
      entity.Property(e => e.MetadataJson).HasColumnType("nvarchar(max)");
      entity.Property(e => e.IpAddress).HasMaxLength(AdminAuditLog.MaxIpAddressLength);
    });

    modelBuilder.Entity<BackofficeRefreshTokenEntity>(entity =>
    {
      entity.ToTable("BackofficeRefreshTokens");
      entity.HasKey(e => e.Id);
      entity.HasIndex(e => e.TokenHash).IsUnique();
      entity.HasIndex(e => e.UserId).HasDatabaseName("IX_BackofficeRefreshTokens_UserId");
      entity.Property(e => e.TokenHash).HasMaxLength(128).IsRequired();
    });
  }
}
