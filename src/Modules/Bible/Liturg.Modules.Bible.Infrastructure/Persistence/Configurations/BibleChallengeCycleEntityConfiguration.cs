using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Liturg.Modules.Bible.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuração Fluent API da tabela <c>bible.BibleChallengeCycles</c> incluindo índice único filtrado de 1 ciclo ativo por usuário.
/// </summary>
public sealed class BibleChallengeCycleEntityConfiguration : IEntityTypeConfiguration<BibleChallengeCycleEntity>
{
  /// <inheritdoc />
  public void Configure(EntityTypeBuilder<BibleChallengeCycleEntity> builder)
  {
    builder.ToTable("BibleChallengeCycles");

    builder.HasKey(e => e.Id);
    builder.Property(e => e.Id).ValueGeneratedNever();

    builder.Property(e => e.UserId).IsRequired();
    builder.Property(e => e.Status)
      .HasConversion<string>()
      .HasMaxLength(24)
      .IsRequired();
    builder.Property(e => e.StartDate).IsRequired();
    builder.Property(e => e.TargetEndDate).IsRequired();
    builder.Property(e => e.CurrentScheduleVersion).IsRequired();
    builder.Property(e => e.RecalculationCount).IsRequired();
    builder.Property(e => e.StartedAtUtc).IsRequired();
    builder.Property(e => e.CompletedAtUtc);
    builder.Property(e => e.ArchivedAtUtc);
    builder.Property(e => e.UpdatedAtUtc).IsRequired();
    builder.Property(e => e.RowVersion).IsRowVersion();

    builder.HasMany(e => e.ScheduleDays)
      .WithOne()
      .HasForeignKey(d => d.CycleId)
      .OnDelete(DeleteBehavior.Cascade);

    builder.HasMany(e => e.Completions)
      .WithOne()
      .HasForeignKey(c => c.CycleId)
      .OnDelete(DeleteBehavior.Cascade);

    // Garante no banco de dados no máximo 1 ciclo Active por usuário autenticado.
    builder.HasIndex(e => e.UserId)
      .IsUnique()
      .HasFilter("[Status] = N'Active'")
      .HasDatabaseName("UX_BibleChallengeCycles_UserId_Active");

    builder.HasIndex(e => new { e.UserId, e.StartedAtUtc })
      .HasDatabaseName("IX_BibleChallengeCycles_UserId_StartedAtUtc");
  }
}
