namespace Liturg.UI.Razor.Models;

/// <summary>
/// Modelo de apresentação imutável da tela do Assistente Bíblico e Catequético.
/// </summary>
public sealed record AssistantScreenModel
{
  /// <summary>
  /// Estado atual de acesso (carregando, não autenticado, paywall, ativo ou offline).
  /// </summary>
  public AssistantAccessState AccessState { get; init; } = AssistantAccessState.Loading;

  /// <summary>
  /// Indica se o usuário possui assinatura ativa confirmada no servidor.
  /// </summary>
  public bool IsPremiumUser => AccessState == AssistantAccessState.Active;

  /// <summary>
  /// Indica se houve indisponibilidade de rede detectada.
  /// </summary>
  public bool IsOffline { get; init; }

  /// <summary>
  /// Rótulo opcional do plano ativo (ex.: <c>Assinatura ativa</c>).
  /// </summary>
  public string? SubscriptionPlanLabel { get; init; }

  /// <summary>
  /// Texto opcional com a data de renovação ou término do ciclo pago.
  /// </summary>
  public string? SubscriptionPeriodEndText { get; init; }

  /// <summary>
  /// Indica se o host atual suporta iniciar a assinatura diretamente.
  /// </summary>
  public bool CanStartSubscription { get; init; } = true;

  /// <summary>
  /// Indica operação de compra ou verificação de recibo em andamento.
  /// </summary>
  public bool IsProcessingSubscription { get; init; }

  /// <summary>
  /// Identificador da sessão atualmente aberta, quando existente.
  /// </summary>
  public Guid? ActiveSessionId { get; init; }

  /// <summary>
  /// Título da sessão atualmente aberta.
  /// </summary>
  public string ActiveSessionTitle { get; init; } = "Nova conversa";

  /// <summary>
  /// Lista de conversas anteriores do assinante.
  /// </summary>
  public IReadOnlyList<AssistantSessionItemModel> Sessions { get; init; } = [];

  /// <summary>
  /// Mensagens ordenadas da sessão ativa.
  /// </summary>
  public IReadOnlyList<AssistantMessageModel> Messages { get; init; } = [];

  /// <summary>
  /// Indica carregamento de sessões ou mensagens em andamento.
  /// </summary>
  public bool IsLoadingSession { get; init; }

  /// <summary>
  /// Indica recebimento progressivo de resposta via SSE.
  /// </summary>
  public bool IsStreaming { get; init; }

  /// <summary>
  /// Mensagem de erro amigável a exibir em destaque sóbrio, quando houver.
  /// </summary>
  public string? ErrorMessage { get; init; }

  /// <summary>
  /// Aviso informativo transitório (ex.: assinatura verificada ou sessão excluída).
  /// </summary>
  public string? NoticeMessage { get; init; }
}
