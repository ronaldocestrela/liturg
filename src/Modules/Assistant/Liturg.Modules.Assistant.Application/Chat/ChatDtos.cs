using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.Modules.Assistant.Domain.Knowledge;

namespace Liturg.Modules.Assistant.Application.Chat;

/// <summary>
/// Resumo de uma sessão conversacional retornado na listagem de histórico do assinante.
/// </summary>
/// <param name="Id">Identificador único da sessão.</param>
/// <param name="Title">Título exibido na lista de conversas.</param>
/// <param name="CreatedAtUtc">Instante UTC de criação.</param>
/// <param name="LastMessageAtUtc">Instante UTC da última mensagem.</param>
/// <param name="MessageCount">Total de mensagens persistidas na sessão.</param>
public sealed record ChatSessionSummaryDto(
  Guid Id,
  string Title,
  DateTimeOffset CreatedAtUtc,
  DateTimeOffset LastMessageAtUtc,
  int MessageCount)
{
  /// <summary>
  /// Converte um resumo de domínio em <see cref="ChatSessionSummaryDto"/>.
  /// </summary>
  public static ChatSessionSummaryDto FromDomain(ChatSessionSummary summary) =>
    new(summary.Id, summary.Title, summary.CreatedAtUtc, summary.LastMessageAtUtc, summary.MessageCount);

  /// <summary>
  /// Converte uma instância de <see cref="ChatSession"/> em <see cref="ChatSessionSummaryDto"/>.
  /// </summary>
  public static ChatSessionSummaryDto FromSession(ChatSession session) =>
    new(session.Id, session.Title, session.CreatedAtUtc, session.LastMessageAtUtc, session.Messages.Count);
}

/// <summary>
/// Citação verificável serializada nos contratos de aplicação e streaming (ADR-0032).
/// </summary>
/// <param name="ChunkId">Identificador do trecho recuperado no acervo.</param>
/// <param name="SourceType">Código canônico da fonte (<c>CIC</c> ou <c>Biblia</c>).</param>
/// <param name="CanonicalReference">Referência canônica (ex.: <c>CIC, n. 1324</c>, <c>Jo 6,51-58</c>).</param>
/// <param name="Excerpt">Trecho correspondente para conferência imediata.</param>
/// <param name="RelevanceScore">Pontuação de relevância normalizada entre 0 e 1.</param>
public sealed record SourceCitationDto(
  Guid ChunkId,
  string SourceType,
  string CanonicalReference,
  string Excerpt,
  double RelevanceScore)
{
  /// <summary>
  /// Converte um <see cref="SourceCitation"/> de domínio para DTO.
  /// </summary>
  public static SourceCitationDto FromDomain(SourceCitation citation) =>
    new(
      citation.ChunkId,
      citation.SourceType.ToCanonicalCode(),
      citation.CanonicalReference,
      citation.Excerpt,
      citation.RelevanceScore);
}

/// <summary>
/// Mensagem individual de uma sessão conversacional.
/// </summary>
/// <param name="Id">Identificador único da mensagem.</param>
/// <param name="Role">Papel do autor (<c>user</c> ou <c>assistant</c>).</param>
/// <param name="Content">Conteúdo textual.</param>
/// <param name="Citations">Citações verificadas vinculadas à resposta.</param>
/// <param name="TokensUsed">Total de tokens contabilizados.</param>
/// <param name="CreatedAtUtc">Instante UTC de criação.</param>
public sealed record ChatMessageDto(
  Guid Id,
  string Role,
  string Content,
  IReadOnlyList<SourceCitationDto> Citations,
  int TokensUsed,
  DateTimeOffset CreatedAtUtc)
{
  /// <summary>
  /// Converte uma <see cref="ChatMessage"/> de domínio para DTO.
  /// </summary>
  public static ChatMessageDto FromDomain(ChatMessage message) =>
    new(
      message.Id,
      message.Role.ToCanonicalCode(),
      message.Content,
      message.Citations.Select(SourceCitationDto.FromDomain).ToArray(),
      message.TokensUsed,
      message.CreatedAtUtc);
}

/// <summary>
/// Detalhes completos de uma sessão conversacional com seu histórico ordenado de mensagens e citações.
/// </summary>
/// <param name="Id">Identificador da sessão.</param>
/// <param name="Title">Título da conversa.</param>
/// <param name="CreatedAtUtc">Instante UTC de criação.</param>
/// <param name="LastMessageAtUtc">Instante UTC da última mensagem.</param>
/// <param name="Messages">Mensagens ordenadas cronologicamente.</param>
public sealed record ChatSessionDetailDto(
  Guid Id,
  string Title,
  DateTimeOffset CreatedAtUtc,
  DateTimeOffset LastMessageAtUtc,
  IReadOnlyList<ChatMessageDto> Messages)
{
  /// <summary>
  /// Converte uma <see cref="ChatSession"/> completa em <see cref="ChatSessionDetailDto"/>.
  /// </summary>
  public static ChatSessionDetailDto FromDomain(ChatSession session) =>
    new(
      session.Id,
      session.Title,
      session.CreatedAtUtc,
      session.LastMessageAtUtc,
      session.Messages.Select(ChatMessageDto.FromDomain).ToArray());
}

/// <summary>
/// Resultado completo (não-streaming) de uma pergunta enviada ao Assistente.
/// </summary>
/// <param name="SessionId">Identificador da sessão.</param>
/// <param name="SessionTitle">Título atualizado da sessão.</param>
/// <param name="MessageId">Identificador da resposta persistida.</param>
/// <param name="Content">Texto completo da resposta.</param>
/// <param name="Citations">Citações verificadas.</param>
/// <param name="TokensUsed">Total de tokens consumidos.</param>
public sealed record AssistantReplyDto(
  Guid SessionId,
  string SessionTitle,
  Guid MessageId,
  string Content,
  IReadOnlyList<SourceCitationDto> Citations,
  int TokensUsed);

/// <summary>
/// Evento tipado emitido durante o streaming SSE do Assistente (ADR-0035: <c>delta</c>, <c>citations</c>, <c>completed</c>, <c>error</c>).
/// </summary>
/// <param name="EventType">Nome do evento SSE.</param>
/// <param name="Delta">Fragmento incremental de texto (preenchido quando <c>EventType == "delta"</c>).</param>
/// <param name="Citations">Lista de citações verificadas (preenchida quando <c>EventType == "citations"</c>).</param>
/// <param name="MessageId">Identificador da mensagem persistida (preenchido quando <c>EventType == "completed"</c>).</param>
/// <param name="TokensUsed">Total de tokens consumidos (preenchido quando <c>EventType == "completed"</c>).</param>
/// <param name="SessionTitle">Título atualizado da sessão (preenchido quando <c>EventType == "completed"</c>).</param>
/// <param name="ErrorCode">Código de erro previsível (preenchido quando <c>EventType == "error"</c>).</param>
/// <param name="ErrorMessage">Mensagem amigável de erro (preenchida quando <c>EventType == "error"</c>).</param>
public sealed record AssistantStreamEvent(
  string EventType,
  string? Delta = null,
  IReadOnlyList<SourceCitationDto>? Citations = null,
  Guid? MessageId = null,
  int? TokensUsed = null,
  string? SessionTitle = null,
  string? ErrorCode = null,
  string? ErrorMessage = null)
{
  /// <summary>
  /// Nome canônico do evento de fragmento de texto.
  /// </summary>
  public const string DeltaEvent = "delta";

  /// <summary>
  /// Nome canônico do evento de citações verificadas.
  /// </summary>
  public const string CitationsEvent = "citations";

  /// <summary>
  /// Nome canônico do evento de conclusão limpa da resposta.
  /// </summary>
  public const string CompletedEvent = "completed";

  /// <summary>
  /// Nome canônico do evento de erro ocorrido após o início do stream.
  /// </summary>
  public const string ErrorEvent = "error";

  /// <summary>
  /// Cria um evento <c>delta</c>.
  /// </summary>
  public static AssistantStreamEvent FromDelta(string text) => new(DeltaEvent, Delta: text);

  /// <summary>
  /// Cria um evento <c>citations</c>.
  /// </summary>
  public static AssistantStreamEvent FromCitations(IReadOnlyList<SourceCitationDto> citations) =>
    new(CitationsEvent, Citations: citations);

  /// <summary>
  /// Cria um evento <c>completed</c>.
  /// </summary>
  public static AssistantStreamEvent FromCompleted(Guid messageId, int tokensUsed, string sessionTitle) =>
    new(CompletedEvent, MessageId: messageId, TokensUsed: tokensUsed, SessionTitle: sessionTitle);

  /// <summary>
  /// Cria um evento <c>error</c>.
  /// </summary>
  public static AssistantStreamEvent FromError(string code, string message) =>
    new(ErrorEvent, ErrorCode: code, ErrorMessage: message);
}
