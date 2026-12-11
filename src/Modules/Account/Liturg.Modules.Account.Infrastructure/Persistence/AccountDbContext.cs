using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Account.Infrastructure.Persistence;

/// <summary>
/// Contexto EF do módulo Account.
/// </summary>
public sealed class AccountDbContext(DbContextOptions<AccountDbContext> options) : DbContext(options)
{
  /// <summary>
  /// Usuários.
  /// </summary>
  public DbSet<UserEntity> Users => Set<UserEntity>();

  /// <summary>
  /// Vínculos de provedor.
  /// </summary>
  public DbSet<ExternalLoginEntity> ExternalLogins => Set<ExternalLoginEntity>();

  /// <summary>
  /// Refresh tokens.
  /// </summary>
  public DbSet<RefreshTokenEntity> RefreshTokens => Set<RefreshTokenEntity>();

  /// <summary>
  /// Favoritos.
  /// </summary>
  public DbSet<FavoriteDocumentEntity> FavoriteDocuments => Set<FavoriteDocumentEntity>();

  /// <summary>
  /// Preferências.
  /// </summary>
  public DbSet<PreferenceDocumentEntity> PreferenceDocuments => Set<PreferenceDocumentEntity>();

  /// <summary>
  /// Progresso de terço.
  /// </summary>
  public DbSet<RosaryProgressEntity> RosaryProgress => Set<RosaryProgressEntity>();

  /// <summary>
  /// Log de conclusões.
  /// </summary>
  public DbSet<CompletionLogEntity> CompletionLogs => Set<CompletionLogEntity>();

  /// <summary>
  /// Log de atividades devocionais.
  /// </summary>
  public DbSet<DevotionalActivityLogEntity> DevotionalActivityLogs => Set<DevotionalActivityLogEntity>();

  /// <inheritdoc />
  protected override void OnModelCreating(ModelBuilder modelBuilder)
  {
    modelBuilder.HasDefaultSchema("account");

    modelBuilder.Entity<UserEntity>(entity =>
    {
      entity.ToTable("Users");
      entity.HasKey(e => e.Id);
      entity.HasIndex(e => e.Email).IsUnique();
      entity.HasIndex(e => e.Status).HasDatabaseName("IX_Users_Status");
      entity.HasIndex(e => e.CreatedAtUtc).HasDatabaseName("IX_Users_CreatedAtUtc");
      entity.Property(e => e.Email).HasMaxLength(320);
      entity.Property(e => e.DisplayName).HasMaxLength(200);
      entity.Property(e => e.PasswordHash).HasMaxLength(500);
      entity.Property(e => e.CreatedAtUtc).HasDefaultValueSql("SYSDATETIMEOFFSET()");
      entity.Property(e => e.Status).HasMaxLength(24).IsRequired().HasDefaultValue("Active");
      entity.Property(e => e.SuspensionReason).HasMaxLength(500);
      entity.Property(e => e.Role).HasMaxLength(24).IsRequired().HasDefaultValue("User");
    });

    modelBuilder.Entity<ExternalLoginEntity>(entity =>
    {
      entity.ToTable("ExternalLogins");
      entity.HasKey(e => new { e.Provider, e.ProviderSubject });
      entity.Property(e => e.ProviderSubject).HasMaxLength(200);
      entity.HasOne<UserEntity>().WithMany().HasForeignKey(e => e.UserId);
    });

    modelBuilder.Entity<RefreshTokenEntity>(entity =>
    {
      entity.ToTable("RefreshTokens");
      entity.HasKey(e => e.Id);
      entity.HasIndex(e => e.TokenHash).IsUnique();
      entity.HasIndex(e => e.UserId).HasDatabaseName("IX_RefreshTokens_UserId");
      entity.Property(e => e.TokenHash).HasMaxLength(128);
    });

    modelBuilder.Entity<FavoriteDocumentEntity>(entity =>
    {
      entity.ToTable("FavoriteDocuments");
      entity.HasKey(e => e.UserId);
      entity.Property(e => e.PrayerIdsJson).HasColumnType("nvarchar(max)");
    });

    modelBuilder.Entity<PreferenceDocumentEntity>(entity =>
    {
      entity.ToTable("PreferenceDocuments");
      entity.HasKey(e => e.UserId);
      entity.Property(e => e.Appearance).HasMaxLength(32);
      entity.Property(e => e.ReadingScale).HasPrecision(5, 2);
    });

    modelBuilder.Entity<RosaryProgressEntity>(entity =>
    {
      entity.ToTable("RosaryProgress");
      entity.HasKey(e => new { e.UserId, e.RosaryKind, e.MysterySet });
      entity.Property(e => e.RosaryKind).HasMaxLength(64);
      entity.Property(e => e.MysterySet).HasMaxLength(64);
    });

    modelBuilder.Entity<CompletionLogEntity>(entity =>
    {
      entity.ToTable("CompletionLogs");
      entity.HasKey(e => e.UserId);
      entity.Property(e => e.EntriesJson).HasColumnType("nvarchar(max)");
    });

    modelBuilder.Entity<DevotionalActivityLogEntity>(entity =>
    {
      entity.ToTable("DevotionalActivityLogs");
      entity.HasKey(e => e.UserId);
      entity.Property(e => e.EntriesJson).HasColumnType("nvarchar(max)");
    });
  }
}