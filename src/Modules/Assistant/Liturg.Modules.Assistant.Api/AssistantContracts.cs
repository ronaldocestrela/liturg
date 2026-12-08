using Liturg.Modules.Assistant.Application.Chat;

namespace Liturg.Modules.Assistant.Api;

/// <summary>
/// Requisição para criação de uma nova sessão conversacional com o Assistente.
/// </summary>
/// <param name="Title">Título opcional inicial da conversa.</param>
public sealed record CreateChatSessionRequest(string? Title = null);

/// <summary>
/// Requisição para envio de uma pergunta em uma sessão existente do Assistente.
/// </summary>
/// <param name="Content">Texto da pergunta do assinante.</param>
public sealed record SendMessageRequest(string Content);

/// <summary>
/// Resumo de sessão retornado nas listagens e na criação de nova conversa.
/// </summary>
/// <param name="Id">Identificador único da sessão.</param>
/// <param name="Title">Título da conversa.</param>
/// <param name="CreatedAtUtc">Instante UTC de criação.</param>
/// <param name="LastMessageAtUtc">Instante UTC da última mensagem.</param>
/// <param name="MessageCount">Total de mensagens na sessão.</param>
public sealed record ChatSessionSummaryResponse(
  Guid Id,
  string Title,
  DateTimeOffset CreatedAtUtc,
  DateTimeOffset LastMessageAtUtc,
  int MessageCount)
{
  /// <summary>
  /// Converte <see cref="ChatSessionSummaryDto"/> em resposta HTTP.
  /// </summary>
  public static ChatSessionSummaryResponse FromDto(ChatSessionSummaryDto dto) =>
    new(dto.Id, dto.Title, dto.CreatedAtUtc, dto.LastMessageAtUtc, dto.MessageCount);
}

/// <summary>
/// Citação verificável da Bíblia Católica ou do Catecismo da Igreja Católica exposta na API (ADR-0032).
/// </summary>
/// <param name="ChunkId">Identificador do trecho recuperado.</param>
/// <param name="SourceType">Código da fonte (<c>CIC</c> ou <c>Biblia</c>).</param>
/// <param name="CanonicalReference">Referência canônica (ex.: <c>CIC, n. 1324</c>, <c>Jo 6,51-58</c>).</param>
/// <param name="Excerpt">Trecho correspondente para leitura imediata.</param>
/// <param name="RelevanceScore">Pontuação de relevância normalizada entre 0 e 1.</param>
public sealed record SourceCitationResponse(
  Guid ChunkId,
  string SourceType,
  string CanonicalReference,
  string Excerpt,
  double RelevanceScore)
{
  /// <summary>
  /// Converte <see cref="SourceCitationDto"/> em resposta HTTP.
  /// </summary>
  public static SourceCitationResponse FromDto(SourceCitationDto dto) =>
    new(dto.ChunkId, dto.SourceType, dto.CanonicalReference, dto.Excerpt, dto.RelevanceScore);
}

/// <summary>
/// Mensagem individual de uma conversa com o Assistente.
/// </summary>
/// <param name="Id">Identificador único da mensagem.</param>
/// <param name="Role">Papel do autor (<c>user</c> ou <c>assistant</c>).</param>
/// <param name="Content">Conteúdo textual da mensagem.</param>
/// <param name="Citations">Citações verificadas vinculadas à resposta.</param>
/// <param name="TokensUsed">Total de tokens contabilizados.</param>
/// <param name="CreatedAtUtc">Instante UTC de criação.</param>
public sealed record ChatMessageResponse(
  Guid Id,
  string Role,
  string Content,
  IReadOnlyList<SourceCitationResponse> Citations,
  int TokensUsed,
  DateTimeOffset CreatedAtUtc)
{
  /// <summary>
  /// Converte <see cref="ChatMessageDto"/> em resposta HTTP.
  /// </summary>
  public static ChatMessageResponse FromDto(ChatMessageDto dto) =>
    new(
      dto.Id,
      dto.Role,
      dto.Content,
      dto.Citations.Select(SourceCitationResponse.FromDto).ToArray(),
      dto.TokensUsed,
      dto.CreatedAtUtc);
}

/// <summary>
/// Detalhes completos de uma sessão conversacional com seu histórico ordenado de mensagens e citações.
/// </summary>
/// <param name="Id">Identificador da sessão.</param>
/// <param name="Title">Título da conversa.</param>
/// <param name="CreatedAtUtc">Instante UTC de criação.</param>
/// <param name="LastMessageAtUtc">Instante UTC da última mensagem.</param>
/// <param name="Messages">Mensagens ordenadas cronologicamente.</param>
public sealed record ChatSessionDetailResponse(
  Guid Id,
  string Title,
  DateTimeOffset CreatedAtUtc,
  DateTimeOffset LastMessageAtUtc,
  IReadOnlyList<ChatMessageResponse> Messages)
{
  /// <summary>
  /// Converte <see cref="ChatSessionDetailDto"/> em resposta HTTP.
  /// </summary>
  public static ChatSessionDetailResponse FromDto(ChatSessionDetailDto dto) =>
    new(
      dto.Id,
      dto.Title,
      dto.CreatedAtUtc,
      dto.LastMessageAtUtc,
      dto.Messages.Select(ChatMessageResponse.FromDto).ToArray());
}

/// <summary>
/// Payload do evento SSE <c>delta</c> contendo um fragmento incremental da resposta (ADR-0035).
/// </summary>
/// <param name="Text">Fragmento textual incremental.</param>
public sealed record AssistantDeltaEvent(string Text);

/// <summary>
/// Payload do evento SSE <c>citations</c> contendo as citações verificadas da resposta (ADR-0035).
/// </summary>
/// <param name="Citations">Lista de citações vinculadas aos trechos recuperados.</param>
public sealed record AssistantCitationsEvent(IReadOnlyList<SourceCitationResponse> Citations);

/// <summary>
/// Payload do evento SSE <c>completed</c> sinalizando conclusão limpa e persistência da resposta (ADR-0035).
/// </summary>
/// <param name="MessageId">Identificador da resposta persistida.</param>
/// <param name="TokensUsed">Total de tokens contabilizados.</param>
/// <param name="SessionTitle">Título atualizado da sessão.</param>
public sealed record AssistantCompletedEvent(Guid MessageId, int TokensUsed, string SessionTitle);

/// <summary>
/// Payload do evento SSE <c>error</c> emitido quando ocorre falha previsível após a abertura do stream (ADR-0035).
/// </summary>
/// <param name="Code">Código de erro padronizado.</param>
/// <param name="Message">Mensagem amigável para exibição na interface.</param>
public sealed record AssistantErrorEvent(string Code, string Message);
