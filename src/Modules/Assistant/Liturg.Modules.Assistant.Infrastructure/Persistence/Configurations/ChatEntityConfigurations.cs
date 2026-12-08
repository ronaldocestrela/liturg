using Liturg.Modules.Assistant.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Liturg.Modules.Assistant.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento EF Core da tabela <c>assistant.chat_sessions</c>.
/// </summary>
public sealed class ChatSessionEntityConfiguration : IEntityTypeConfiguration<ChatSessionEntity>
{
  /// <inheritdoc />
  public void Configure(EntityTypeBuilder<ChatSessionEntity> builder)
  {
    builder.ToTable("chat_sessions", AssistantModule.SchemaName);
    builder.HasKey(x => x.Id);

    builder.Property(x => x.UserId).IsRequired();
    builder.Property(x => x.Title).HasMaxLength(120).IsRequired();
    builder.Property(x => x.CreatedAtUtc).IsRequired();
    builder.Property(x => x.LastMessageAtUtc).IsRequired();

    builder.HasIndex(x => new { x.UserId, x.LastMessageAtUtc })
      .IsDescending(false, true)
      .HasDatabaseName("IX_chat_sessions_user_last_message");

    builder.HasMany(x => x.Messages)
      .WithOne(m => m.Session)
      .HasForeignKey(m => m.SessionId)
      .OnDelete(DeleteBehavior.Cascade);
  }
}

/// <summary>
/// Mapeamento EF Core da tabela <c>assistant.chat_messages</c>.
/// </summary>
public sealed class ChatMessageEntityConfiguration : IEntityTypeConfiguration<ChatMessageEntity>
{
  /// <inheritdoc />
  public void Configure(EntityTypeBuilder<ChatMessageEntity> builder)
  {
    builder.ToTable("chat_messages", AssistantModule.SchemaName);
    builder.HasKey(x => x.Id);

    builder.Property(x => x.SessionId).IsRequired();
    builder.Property(x => x.UserId).IsRequired();
    builder.Property(x => x.Role).HasMaxLength(16).IsRequired();
    builder.Property(x => x.Content).IsRequired();
    builder.Property(x => x.CitationsJson).IsRequired();
    builder.Property(x => x.TokensUsed).IsRequired();
    builder.Property(x => x.CreatedAtUtc).IsRequired();

    builder.HasIndex(x => new { x.SessionId, x.CreatedAtUtc })
      .HasDatabaseName("IX_chat_messages_session_created");

    builder.HasIndex(x => new { x.UserId, x.Role, x.CreatedAtUtc })
      .HasDatabaseName("IX_chat_messages_user_role_created");
  }
}
