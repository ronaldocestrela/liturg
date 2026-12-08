using Liturg.Modules.Subscriptions.Application;
using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.Modules.Subscriptions.Domain;

namespace Liturg.Modules.Subscriptions.Api;

/// <summary>
/// Requisição para validação síncrona de recibo de compra pós-checkout.
/// </summary>
/// <param name="Provider">Provedor de pagamento (<c>stripe</c>, <c>google-play</c> ou <c>apple-app-store</c>).</param>
/// <param name="ReceiptToken">Recibo, token de compra ou ID de sessão de checkout.</param>
/// <param name="ProductId">Identificador opcional do produto/plano na loja.</param>
public sealed record VerifyReceiptRequest(
  string Provider,
  string ReceiptToken,
  string? ProductId = null);

/// <summary>
/// Contrato HTTP com o estado atual da assinatura do usuário autenticado.
/// </summary>
/// <param name="HasActiveAccess">Indica se o usuário possui acesso pago ativo no servidor.</param>
/// <param name="Status">Estado atual do ciclo de vida da assinatura, quando existente.</param>
/// <param name="Provider">Provedor de pagamento onde a assinatura foi contratada.</param>
/// <param name="PlanCode">Código do plano contratado.</param>
/// <param name="CurrentPeriodEndUtc">Data e hora em UTC de encerramento do ciclo pago atual.</param>
/// <param name="UpdatedAtUtc">Data e hora em UTC da última atualização registrada.</param>
public sealed record CurrentSubscriptionResponse(
  bool HasActiveAccess,
  string? Status,
  string? Provider,
  string? PlanCode,
  DateTimeOffset? CurrentPeriodEndUtc,
  DateTimeOffset? UpdatedAtUtc)
{
  /// <summary>
  /// Converte <see cref="CurrentSubscriptionDto"/> para o contrato HTTP.
  /// </summary>
  public static CurrentSubscriptionResponse FromDto(CurrentSubscriptionDto dto) =>
    new(
      dto.HasActiveAccess,
      dto.Status?.ToString(),
      dto.Provider?.ToString(),
      dto.PlanCode,
      dto.CurrentPeriodEndUtc,
      dto.UpdatedAtUtc);
}

/// <summary>
/// Contrato HTTP retornado ao validar acesso exclusivo de assinantes.
/// </summary>
/// <param name="HasActiveAccess">Indica acesso ativo confirmado no servidor.</param>
/// <param name="PlanCode">Código do plano vigente.</param>
/// <param name="CurrentPeriodEndUtc">Término do ciclo pago atual em UTC.</param>
public sealed record SubscriptionAccessResponse(
  bool HasActiveAccess,
  string? PlanCode,
  DateTimeOffset? CurrentPeriodEndUtc)
{
  /// <summary>
  /// Converte <see cref="SubscriptionAccessDto"/> para o contrato HTTP.
  /// </summary>
  public static SubscriptionAccessResponse FromDto(SubscriptionAccessDto dto) =>
    new(dto.HasActiveAccess, dto.PlanCode, dto.CurrentPeriodEndUtc);
}

/// <summary>
/// Contrato HTTP de confirmação de recebimento e processamento de webhook de assinatura.
/// </summary>
/// <param name="Status">Indica se o evento foi processado (<c>Processed</c>) ou ignorado por idempotência (<c>Duplicate</c>).</param>
/// <param name="EventId">Identificador externo do evento recebido.</param>
/// <param name="EventKind">Classificação normalizada aplicada ao evento.</param>
public sealed record WebhookAckResponse(
  string Status,
  string EventId,
  string EventKind)
{
  /// <summary>
  /// Converte <see cref="WebhookProcessingResult"/> para o contrato HTTP.
  /// </summary>
  public static WebhookAckResponse FromResult(WebhookProcessingResult result) =>
    new(result.Status.ToString(), result.EventId, result.EventKind.ToString());
}
