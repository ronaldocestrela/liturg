using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Domain.Chat;

/// <summary>
/// Entidade que representa uma mensagem individual (do assinante ou do Assistente) em uma sessão conversacional.
/// </summary>
public sealed class ChatMessage
{
  private ChatMessage(
    Guid id,
    Guid sessionId,
    Guid userId,
    ChatMessageRole role,
    string content,
    IReadOnlyList<SourceCitation> citations,
    int tokensUsed,
    DateTimeOffset createdAtUtc)
  {
    Id = id;
    SessionId = sessionId;
    UserId = userId;
    Role = role;
    Content = content;
    Citations = citations;
    TokensUsed = tokensUsed;
    CreatedAtUtc = createdAtUtc;
  }

  /// <summary>
  /// Identificador único da mensagem.
  /// </summary>
  public Guid Id { get; }

  /// <summary>
  /// Identificador da sessão conversacional à qual a mensagem pertence.
  /// </summary>
  public Guid SessionId { get; }

  /// <summary>
  /// Identificador do assinante proprietário da sessão (utilizado também na apuração de cotas).
  /// </summary>
  public Guid UserId { get; }

  /// <summary>
  /// Papel do autor (<see cref="ChatMessageRole.User"/> ou <see cref="ChatMessageRole.Assistant"/>).
  /// </summary>
  public ChatMessageRole Role { get; }

  /// <summary>
  /// Conteúdo textual da mensagem.
  /// </summary>
  public string Content { get; }

  /// <summary>
  /// Citações verificáveis da Bíblia Católica e do CIC vinculadas à resposta.
  /// </summary>
  public IReadOnlyList<SourceCitation> Citations { get; }

  /// <summary>
  /// Total de tokens contabilizados nesta mensagem (0 para mensagens do usuário ou abstenções sem chamada ao LLM).
  /// </summary>
  public int TokensUsed { get; }

  /// <summary>
  /// Instante UTC de criação da mensagem.
  /// </summary>
  public DateTimeOffset CreatedAtUtc { get; }

  /// <summary>
  /// Cria uma nova mensagem enviada pelo assinante.
  /// </summary>
  /// <param name="sessionId">Identificador da sessão.</param>
  /// <param name="userId">Identificador do assinante.</param>
  /// <param name="content">Pergunta já sanitizada.</param>
  /// <param name="createdAtUtc">Instante UTC da mensagem.</param>
  /// <param name="id">Identificador opcional.</param>
  /// <returns><see cref="Result{T}"/> com a mensagem validada.</returns>
  public static Result<ChatMessage> CreateUserMessage(
    Guid sessionId,
    Guid userId,
    string content,
    DateTimeOffset createdAtUtc,
    Guid? id = null)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<ChatMessage>(ChatErrors.InvalidUserId);
    }

    if (string.IsNullOrWhiteSpace(content))
    {
      return Result.Failure<ChatMessage>(ChatErrors.EmptyQuestion);
    }

    return Result.Success(
      new ChatMessage(
        id ?? Guid.NewGuid(),
        sessionId,
        userId,
        ChatMessageRole.User,
        content.Trim(),
        [],
        0,
        createdAtUtc));
  }

  /// <summary>
  /// Cria uma nova mensagem de resposta concluída do Assistente com citações verificáveis e contabilização de tokens.
  /// </summary>
  /// <param name="sessionId">Identificador da sessão.</param>
  /// <param name="userId">Identificador do assinante.</param>
  /// <param name="content">Texto final da resposta.</param>
  /// <param name="citations">Citações verificadas contra os trechos recuperados.</param>
  /// <param name="tokensUsed">Total de tokens consumidos na geração.</param>
  /// <param name="createdAtUtc">Instante UTC de conclusão da resposta.</param>
  /// <param name="id">Identificador opcional.</param>
  /// <returns><see cref="Result{T}"/> com a mensagem validada.</returns>
  public static Result<ChatMessage> CreateAssistantMessage(
    Guid sessionId,
    Guid userId,
    string content,
    IReadOnlyList<SourceCitation> citations,
    int tokensUsed,
    DateTimeOffset createdAtUtc,
    Guid? id = null)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<ChatMessage>(ChatErrors.InvalidUserId);
    }

    if (string.IsNullOrWhiteSpace(content))
    {
      return Result.Failure<ChatMessage>(ChatErrors.ChatProviderUnavailable);
    }

    var safeCitations = citations is null ? [] : citations.ToArray();
    var safeTokens = Math.Max(0, tokensUsed);

    return Result.Success(
      new ChatMessage(
        id ?? Guid.NewGuid(),
        sessionId,
        userId,
        ChatMessageRole.Assistant,
        content.Trim(),
        safeCitations,
        safeTokens,
        createdAtUtc));
  }

  /// <summary>
  /// Reconstitui uma mensagem previamente persistida no repositório.
  /// </summary>
  public static ChatMessage Reconstitute(
    Guid id,
    Guid sessionId,
    Guid userId,
    ChatMessageRole role,
    string content,
    IReadOnlyList<SourceCitation> citations,
    int tokensUsed,
    DateTimeOffset createdAtUtc) =>
    new(id, sessionId, userId, role, content, citations, tokensUsed, createdAtUtc);
}
