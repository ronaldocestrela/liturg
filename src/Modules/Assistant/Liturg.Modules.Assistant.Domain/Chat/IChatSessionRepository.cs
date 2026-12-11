using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Domain.Chat;

/// <summary>
/// Projeção resumida de uma sessão conversacional para listagem no histórico do assinante.
/// </summary>
/// <param name="Id">Identificador da sessão.</param>
/// <param name="Title">Título da conversa.</param>
/// <param name="CreatedAtUtc">Instante UTC de criação.</param>
/// <param name="LastMessageAtUtc">Instante UTC da última interação.</param>
/// <param name="MessageCount">Quantidade total de mensagens persistidas na sessão.</param>
public sealed record ChatSessionSummary(
  Guid Id,
  string Title,
  DateTimeOffset CreatedAtUtc,
  DateTimeOffset LastMessageAtUtc,
  int MessageCount);

/// <summary>
/// Resumo de consumo acumulado do assinante para aplicação de cotas diária e mensal (ADR-0038).
/// </summary>
/// <param name="DailyMessageCount">Quantidade de perguntas concluídas no dia UTC atual.</param>
/// <param name="MonthlyTokensUsed">Total de tokens consumidos pelo assinante no mês UTC atual.</param>
public sealed record AssistantUsageSummary(
  int DailyMessageCount,
  long MonthlyTokensUsed);

/// <summary>
/// Repositório de persistência e consulta de sessões, mensagens e cotas do Assistente no schema <c>assistant</c>.
/// </summary>
public interface IChatSessionRepository
{
  /// <summary>
  /// Persiste uma nova sessão conversacional.
  /// </summary>
  /// <param name="session">Sessão criada no domínio.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result"/> indicando sucesso ou falha previsível de persistência.</returns>
  Task<Result> CreateAsync(ChatSession session, CancellationToken cancellationToken = default);

  /// <summary>
  /// Lista as sessões de um assinante ordenadas da mais recente para a mais antiga.
  /// </summary>
  /// <param name="userId">Identificador do assinante.</param>
  /// <param name="limit">Quantidade máxima de sessões retornadas.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com os resumos das sessões.</returns>
  Task<Result<IReadOnlyList<ChatSessionSummary>>> ListByUserAsync(
    Guid userId,
    int limit,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Carrega uma sessão específica com todas as suas mensagens e citações, restringindo ao proprietário.
  /// </summary>
  /// <param name="sessionId">Identificador da sessão.</param>
  /// <param name="userId">Identificador do assinante proprietário.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com a sessão encontrada ou <c>null</c> quando inexistente.</returns>
  Task<Result<ChatSession?>> GetByIdWithMessagesAsync(
    Guid sessionId,
    Guid userId,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Persiste atomicamente um turno concluído (pergunta + resposta) e atualiza metadados da sessão.
  /// </summary>
  /// <param name="session">Sessão atualizada (título e timestamp).</param>
  /// <param name="userMessage">Mensagem do assinante.</param>
  /// <param name="assistantMessage">Resposta concluída do Assistente com citações e tokens.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result"/> indicando sucesso ou falha previsível.</returns>
  Task<Result> AppendExchangeAsync(
    ChatSession session,
    ChatMessage userMessage,
    ChatMessage assistantMessage,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Exclui uma sessão pertencente ao assinante informado, removendo suas mensagens em cascata.
  /// </summary>
  /// <param name="sessionId">Identificador da sessão.</param>
  /// <param name="userId">Identificador do assinante proprietário.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com <c>true</c> quando removida ou <c>false</c> quando inexistente.</returns>
  Task<Result<bool>> DeleteAsync(
    Guid sessionId,
    Guid userId,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Consulta o consumo diário de mensagens e mensal de tokens do assinante para validação de cotas.
  /// </summary>
  /// <param name="userId">Identificador do assinante.</param>
  /// <param name="dayStartUtc">Início do dia UTC corrente.</param>
  /// <param name="monthStartUtc">Início do mês UTC corrente.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com o resumo de consumo do período.</returns>
  Task<Result<AssistantUsageSummary>> GetUsageSummaryAsync(
    Guid userId,
    DateTimeOffset dayStartUtc,
    DateTimeOffset monthStartUtc,
    CancellationToken cancellationToken = default);
}
