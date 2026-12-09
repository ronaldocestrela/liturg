using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Domain.Chat;

/// <summary>
/// Catálogo de erros de domínio, autorização, cota e integração previsíveis do chat conversacional do Assistente.
/// </summary>
public static class ChatErrors
{
  /// <summary>
  /// Identificador de usuário vazio ou inválido.
  /// </summary>
  public static readonly Error InvalidUserId = new(
    "assistant.chat.invalid_user_id",
    "O identificador do usuário autenticado é obrigatório.",
    ErrorType.Validation);

  /// <summary>
  /// Pergunta enviada pelo usuário vazia ou composta apenas por espaços.
  /// </summary>
  public static readonly Error EmptyQuestion = new(
    "assistant.chat.empty_question",
    "Escreva uma pergunta para consultar o Assistente Bíblico e Catequético.",
    ErrorType.Validation);

  /// <summary>
  /// Pergunta excede o tamanho máximo permitido.
  /// </summary>
  public static readonly Error QuestionTooLong = new(
    "assistant.chat.question_too_long",
    "A pergunta excede o limite máximo de caracteres permitido.",
    ErrorType.Validation);

  /// <summary>
  /// Tentativa explícita de alterar instruções internas ou contornar o escopo doutrinário do Assistente (ADR-0040).
  /// </summary>
  public static readonly Error PromptInjectionDetected = new(
    "assistant.chat.prompt_injection_detected",
    "Sua mensagem contém instruções que fogem ao escopo do Assistente Bíblico e Catequético. Reformule a pergunta sobre a Bíblia Católica ou o Catecismo da Igreja Católica.",
    ErrorType.Validation);

  /// <summary>
  /// Título de sessão inválido ou acima do tamanho permitido.
  /// </summary>
  public static readonly Error InvalidSessionTitle = new(
    "assistant.chat.invalid_session_title",
    "O título da conversa excede o tamanho máximo permitido.",
    ErrorType.Validation);

  /// <summary>
  /// Citação de fonte inválida ou sem referência canônica.
  /// </summary>
  public static readonly Error InvalidCitation = new(
    "assistant.chat.invalid_citation",
    "Os metadados da citação de fonte oficial são inválidos.",
    ErrorType.Validation);

  /// <summary>
  /// Sessão conversacional inexistente ou não pertencente ao usuário autenticado.
  /// </summary>
  public static readonly Error SessionNotFound = new(
    "assistant.chat.session_not_found",
    "A conversa solicitada não foi encontrada.",
    ErrorType.NotFound);

  /// <summary>
  /// Usuário autenticado sem assinatura ativa para utilizar o Assistente (ADR-0034).
  /// </summary>
  public static readonly Error InactiveSubscription = new(
    "assistant.chat.inactive_subscription",
    "O Assistente Bíblico e Catequético é exclusivo para assinantes com plano ativo.",
    ErrorType.Forbidden);

  /// <summary>
  /// Assinante atingiu a cota diária de perguntas ao Assistente.
  /// </summary>
  public static readonly Error DailyMessageQuotaExceeded = new(
    "assistant.chat.daily_message_quota_exceeded",
    "Você atingiu o limite diário de perguntas ao Assistente. Tente novamente amanhã.",
    ErrorType.RateLimit);

  /// <summary>
  /// Assinante atingiu a cota mensal de tokens do Assistente.
  /// </summary>
  public static readonly Error MonthlyTokenQuotaExceeded = new(
    "assistant.chat.monthly_token_quota_exceeded",
    "Você atingiu a cota mensal de uso do Assistente para o período atual.",
    ErrorType.RateLimit);

  /// <summary>
  /// Provedor de geração de texto não configurado no ambiente do host.
  /// </summary>
  public static readonly Error ChatProviderNotConfigured = new(
    "assistant.chat.provider_not_configured",
    "O provedor de inteligência artificial do Assistente não está configurado no servidor.",
    ErrorType.ExternalFailure);

  /// <summary>
  /// Provedor de geração de texto indisponível ou retornou erro durante o atendimento.
  /// </summary>
  public static readonly Error ChatProviderUnavailable = new(
    "assistant.chat.provider_unavailable",
    "Não foi possível concluir a resposta do Assistente no momento. Tente novamente em instantes.",
    ErrorType.ExternalFailure);

  /// <summary>
  /// Falha ao persistir ou consultar conversas no SQL Server.
  /// </summary>
  public static readonly Error PersistenceFailure = new(
    "assistant.chat.persistence_failure",
    "Não foi possível acessar o histórico de conversas no momento.",
    ErrorType.ExternalFailure);

  /// <summary>
  /// Metadados inválidos ao registrar um evento no ledger de consumo de LLM (ADR-0043).
  /// </summary>
  public static readonly Error InvalidUsageEvent = new(
    "assistant.usage.invalid_event",
    "Os dados do evento de consumo de IA são inválidos.",
    ErrorType.Validation);

  /// <summary>
  /// Parâmetros inválidos para sobrescrita temporária de cota de LLM (ADR-0044).
  /// </summary>
  public static readonly Error InvalidQuotaOverride = new(
    "assistant.quota.invalid_override",
    "Os limites ou a data de expiração do override de cota de LLM são inválidos.",
    ErrorType.Validation);

  /// <summary>
  /// Parâmetros de período, granularidade, limite ou paginação inválidos nas consultas analíticas de LLM (ADR-0045).
  /// </summary>
  public static readonly Error InvalidAnalyticsFilter = new(
    "assistant.analytics.invalid_filter",
    "Os parâmetros de período, granularidade, limite ou filtro analítico informados são inválidos.",
    ErrorType.Validation);
}
