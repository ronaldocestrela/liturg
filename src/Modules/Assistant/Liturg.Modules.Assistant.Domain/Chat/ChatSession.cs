using Liturg.Modules.Assistant.Domain.Knowledge;
using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Domain.Chat;

/// <summary>
/// Agregado raiz que representa uma conversa do assinante com o Assistente Bíblico e Catequético.
/// </summary>
public sealed class ChatSession
{
  /// <summary>
  /// Título padrão atribuído a uma nova conversa antes da primeira pergunta.
  /// </summary>
  public const string DefaultTitle = "Nova conversa";

  /// <summary>
  /// Comprimento máximo permitido para o título de uma conversa.
  /// </summary>
  public const int MaxTitleLength = 120;

  private readonly List<ChatMessage> _messages;

  private ChatSession(
    Guid id,
    Guid userId,
    string title,
    DateTimeOffset createdAtUtc,
    DateTimeOffset lastMessageAtUtc,
    List<ChatMessage> messages)
  {
    Id = id;
    UserId = userId;
    Title = title;
    CreatedAtUtc = createdAtUtc;
    LastMessageAtUtc = lastMessageAtUtc;
    _messages = messages;
  }

  /// <summary>
  /// Identificador único da sessão conversacional.
  /// </summary>
  public Guid Id { get; }

  /// <summary>
  /// Identificador do assinante proprietário da sessão.
  /// </summary>
  public Guid UserId { get; }

  /// <summary>
  /// Título exibido no histórico de conversas.
  /// </summary>
  public string Title { get; private set; }

  /// <summary>
  /// Instante UTC de criação da sessão.
  /// </summary>
  public DateTimeOffset CreatedAtUtc { get; }

  /// <summary>
  /// Instante UTC da última mensagem registrada (ou de criação quando ainda vazia).
  /// </summary>
  public DateTimeOffset LastMessageAtUtc { get; private set; }

  /// <summary>
  /// Coleção ordenada de mensagens persistidas na sessão.
  /// </summary>
  public IReadOnlyList<ChatMessage> Messages => _messages;

  /// <summary>
  /// Cria uma nova sessão conversacional para o usuário informado.
  /// </summary>
  /// <param name="userId">Identificador do assinante.</param>
  /// <param name="title">Título opcional da conversa (usa <see cref="DefaultTitle"/> quando omitido).</param>
  /// <param name="nowUtc">Instante UTC atual.</param>
  /// <param name="id">Identificador opcional da sessão.</param>
  /// <returns><see cref="Result{T}"/> com a sessão criada ou erro de validação.</returns>
  public static Result<ChatSession> Create(
    Guid userId,
    string? title,
    DateTimeOffset nowUtc,
    Guid? id = null)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<ChatSession>(ChatErrors.InvalidUserId);
    }

    var normalizedTitle = string.IsNullOrWhiteSpace(title)
      ? DefaultTitle
      : KnowledgeChunk.NormalizeWhitespace(title);

    if (normalizedTitle.Length > MaxTitleLength)
    {
      return Result.Failure<ChatSession>(ChatErrors.InvalidSessionTitle);
    }

    return Result.Success(
      new ChatSession(
        id ?? Guid.NewGuid(),
        userId,
        normalizedTitle,
        nowUtc,
        nowUtc,
        []));
  }

  /// <summary>
  /// Reconstitui uma sessão conversacional previamente persistida no repositório.
  /// </summary>
  public static ChatSession Reconstitute(
    Guid id,
    Guid userId,
    string title,
    DateTimeOffset createdAtUtc,
    DateTimeOffset lastMessageAtUtc,
    IEnumerable<ChatMessage> messages) =>
    new(
      id,
      userId,
      string.IsNullOrWhiteSpace(title) ? DefaultTitle : title,
      createdAtUtc,
      lastMessageAtUtc,
      messages.OrderBy(m => m.CreatedAtUtc).ToList());

  /// <summary>
  /// Verifica se a sessão pertence ao usuário informado.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <returns><c>true</c> quando o usuário é o proprietário da sessão.</returns>
  public bool BelongsTo(Guid userId) => userId != Guid.Empty && UserId == userId;

  /// <summary>
  /// Registra um turno completo (pergunta do assinante + resposta concluída do Assistente) na sessão (ADR-0035).
  /// </summary>
  /// <param name="userQuestion">Pergunta sanitizada do assinante.</param>
  /// <param name="assistantAnswer">Resposta concluída do Assistente.</param>
  /// <param name="citations">Citações verificadas vinculadas aos trechos recuperados.</param>
  /// <param name="tokensUsed">Total de tokens consumidos na resposta.</param>
  /// <param name="nowUtc">Instante UTC de conclusão do turno.</param>
  /// <returns><see cref="Result{T}"/> contendo o par de mensagens criadas.</returns>
  public Result<(ChatMessage UserMessage, ChatMessage AssistantMessage)> RecordCompletedExchange(
    string userQuestion,
    string assistantAnswer,
    IReadOnlyList<SourceCitation> citations,
    int tokensUsed,
    DateTimeOffset nowUtc)
  {
    var userMsgResult = ChatMessage.CreateUserMessage(Id, UserId, userQuestion, nowUtc);
    if (userMsgResult.IsFailure)
    {
      return Result.Failure<(ChatMessage, ChatMessage)>(userMsgResult.Error);
    }

    // Garante ordenação determinística da resposta imediatamente após a pergunta no mesmo turno.
    var assistantTimestamp = nowUtc.AddMilliseconds(1);
    var assistantMsgResult = ChatMessage.CreateAssistantMessage(
      Id,
      UserId,
      assistantAnswer,
      citations,
      tokensUsed,
      assistantTimestamp);
    if (assistantMsgResult.IsFailure)
    {
      return Result.Failure<(ChatMessage, ChatMessage)>(assistantMsgResult.Error);
    }

    if (string.Equals(Title, DefaultTitle, StringComparison.Ordinal))
    {
      Title = DeriveTitleFromQuestion(userMsgResult.Value.Content);
    }

    _messages.Add(userMsgResult.Value);
    _messages.Add(assistantMsgResult.Value);
    LastMessageAtUtc = nowUtc;

    return Result.Success((userMsgResult.Value, assistantMsgResult.Value));
  }

  /// <summary>
  /// Deriva um título conciso a partir da primeira pergunta enviada na sessão.
  /// </summary>
  /// <param name="question">Pergunta sanitizada.</param>
  /// <returns>Título truncado em até 80 caracteres.</returns>
  public static string DeriveTitleFromQuestion(string question)
  {
    var normalized = KnowledgeChunk.NormalizeWhitespace(question);
    if (string.IsNullOrWhiteSpace(normalized))
    {
      return DefaultTitle;
    }

    const int autoTitleMaxLength = 80;
    return normalized.Length <= autoTitleMaxLength
      ? normalized
      : $"{normalized[..(autoTitleMaxLength - 3)].TrimEnd()}...";
  }
}
