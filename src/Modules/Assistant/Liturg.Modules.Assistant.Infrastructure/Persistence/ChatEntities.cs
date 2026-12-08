namespace Liturg.Modules.Assistant.Infrastructure.Persistence;

/// <summary>
/// Entidade de persistência EF Core para uma sessão conversacional no schema <c>assistant</c>.
/// </summary>
public sealed class ChatSessionEntity
{
  /// <summary>
  /// Identificador único da sessão.
  /// </summary>
  public Guid Id { get; set; }

  /// <summary>
  /// Identificador do assinante proprietário.
  /// </summary>
  public Guid UserId { get; set; }

  /// <summary>
  /// Título da conversa.
  /// </summary>
  public string Title { get; set; } = string.Empty;

  /// <summary>
  /// Instante UTC de criação.
  /// </summary>
  public DateTimeOffset CreatedAtUtc { get; set; }

  /// <summary>
  /// Instante UTC da última mensagem registrada.
  /// </summary>
  public DateTimeOffset LastMessageAtUtc { get; set; }

  /// <summary>
  /// Mensagens pertencentes à sessão.
  /// </summary>
  public List<ChatMessageEntity> Messages { get; set; } = [];
}

/// <summary>
/// Entidade de persistência EF Core para uma mensagem individual no schema <c>assistant</c>.
/// </summary>
public sealed class ChatMessageEntity
{
  /// <summary>
  /// Identificador único da mensagem.
  /// </summary>
  public Guid Id { get; set; }

  /// <summary>
  /// Identificador da sessão proprietária.
  /// </summary>
  public Guid SessionId { get; set; }

  /// <summary>
  /// Identificador do assinante (indexado para apuração rápida de cotas diária e mensal).
  /// </summary>
  public Guid UserId { get; set; }

  /// <summary>
  /// Código canônico do papel (<c>user</c> ou <c>assistant</c>).
  /// </summary>
  public string Role { get; set; } = string.Empty;

  /// <summary>
  /// Conteúdo textual da mensagem.
  /// </summary>
  public string Content { get; set; } = string.Empty;

  /// <summary>
  /// Lista serializada em JSON das citações verificadas (<c>SourceCitation</c>).
  /// </summary>
  public string CitationsJson { get; set; } = "[]";

  /// <summary>
  /// Total de tokens consumidos na mensagem.
  /// </summary>
  public int TokensUsed { get; set; }

  /// <summary>
  /// Instante UTC de criação da mensagem.
  /// </summary>
  public DateTimeOffset CreatedAtUtc { get; set; }

  /// <summary>
  /// Referência de navegação para a sessão proprietária.
  /// </summary>
  public ChatSessionEntity Session { get; set; } = null!;
}
