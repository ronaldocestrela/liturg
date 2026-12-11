namespace Liturg.Client.Shared.ApiContracts;

/// <summary>
/// Requisição JSON para criação de nova sessão conversacional com o Assistente.
/// </summary>
/// <param name="Title">Título opcional inicial da conversa.</param>
public sealed record CreateChatSessionRequestJson(string? Title = null);

/// <summary>
/// Requisição JSON para envio de uma pergunta em uma sessão existente do Assistente.
/// </summary>
/// <param name="Content">Texto da pergunta enviada pelo assinante.</param>
public sealed record SendMessageRequestJson(string Content);

/// <summary>
/// Resumo de sessão retornado pela API do Assistente.
/// </summary>
/// <param name="Id">Identificador único da sessão.</param>
/// <param name="Title">Título da conversa.</param>
/// <param name="CreatedAtUtc">Instante UTC de criação.</param>
/// <param name="LastMessageAtUtc">Instante UTC da última mensagem.</param>
/// <param name="MessageCount">Total de mensagens na sessão.</param>
public sealed record ChatSessionSummaryJson(
  Guid Id,
  string Title,
  DateTimeOffset CreatedAtUtc,
  DateTimeOffset LastMessageAtUtc,
  int MessageCount);

/// <summary>
/// Citação verificável da Bíblia Católica ou do Catecismo da Igreja Católica.
/// </summary>
/// <param name="ChunkId">Identificador do trecho recuperado.</param>
/// <param name="SourceType">Código da fonte (<c>CIC</c> ou <c>Biblia</c>).</param>
/// <param name="CanonicalReference">Referência canônica (ex.: <c>CIC, n. 1324</c>).</param>
/// <param name="Excerpt">Trecho correspondente recuperado.</param>
/// <param name="RelevanceScore">Pontuação de relevância entre 0 e 1.</param>
public sealed record SourceCitationJson(
  Guid ChunkId,
  string SourceType,
  string CanonicalReference,
  string Excerpt,
  double RelevanceScore);

/// <summary>
/// Mensagem individual de uma conversa retornada pela API do Assistente.
/// </summary>
/// <param name="Id">Identificador único da mensagem.</param>
/// <param name="Role">Papel do autor (<c>user</c> ou <c>assistant</c>).</param>
/// <param name="Content">Texto da mensagem.</param>
/// <param name="Citations">Citações verificadas vinculadas à resposta.</param>
/// <param name="TokensUsed">Total de tokens contabilizados.</param>
/// <param name="CreatedAtUtc">Instante UTC de criação.</param>
public sealed record ChatMessageJson(
  Guid Id,
  string Role,
  string Content,
  IReadOnlyList<SourceCitationJson> Citations,
  int TokensUsed,
  DateTimeOffset CreatedAtUtc);

/// <summary>
/// Detalhes completos de uma conversa com suas mensagens e citações.
/// </summary>
/// <param name="Id">Identificador único da sessão.</param>
/// <param name="Title">Título da conversa.</param>
/// <param name="CreatedAtUtc">Instante UTC de criação.</param>
/// <param name="LastMessageAtUtc">Instante UTC da última mensagem.</param>
/// <param name="Messages">Mensagens ordenadas cronologicamente.</param>
public sealed record ChatSessionDetailJson(
  Guid Id,
  string Title,
  DateTimeOffset CreatedAtUtc,
  DateTimeOffset LastMessageAtUtc,
  IReadOnlyList<ChatMessageJson> Messages);

/// <summary>
/// Payload do evento SSE <c>delta</c>.
/// </summary>
/// <param name="Text">Fragmento incremental de texto.</param>
public sealed record AssistantDeltaEventJson(string Text);

/// <summary>
/// Payload do evento SSE <c>citations</c>.
/// </summary>
/// <param name="Citations">Citações verificadas vinculadas à resposta.</param>
public sealed record AssistantCitationsEventJson(IReadOnlyList<SourceCitationJson> Citations);

/// <summary>
/// Payload do evento SSE <c>completed</c>.
/// </summary>
/// <param name="MessageId">Identificador da resposta persistida.</param>
/// <param name="TokensUsed">Total de tokens contabilizados.</param>
/// <param name="SessionTitle">Título atualizado da sessão.</param>
public sealed record AssistantCompletedEventJson(Guid MessageId, int TokensUsed, string SessionTitle);

/// <summary>
/// Payload do evento SSE <c>error</c>.
/// </summary>
/// <param name="Code">Código de erro padronizado.</param>
/// <param name="Message">Mensagem amigável para exibição.</param>
public sealed record AssistantErrorEventJson(string Code, string Message);

/// <summary>
/// Tipo de evento recebido durante o streaming SSE do Assistente (ADR-0035).
/// </summary>
public enum AssistantStreamChunkKind
{
  /// <summary>Fragmento textual incremental.</summary>
  Delta,

  /// <summary>Lista de citações verificadas.</summary>
  Citations,

  /// <summary>Conclusão limpa com metadados finais.</summary>
  Completed,

  /// <summary>Falha previsível ocorrida após a abertura do stream.</summary>
  Error
}

/// <summary>
/// Evento SSE normalizado consumido pelo <see cref="Services.AssistantChatService"/>.
/// </summary>
public sealed record AssistantStreamChunk(
  AssistantStreamChunkKind Kind,
  string? DeltaText = null,
  IReadOnlyList<SourceCitationJson>? Citations = null,
  Guid? MessageId = null,
  int? TokensUsed = null,
  string? SessionTitle = null,
  string? ErrorCode = null,
  string? ErrorMessage = null);
