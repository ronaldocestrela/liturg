namespace Liturg.Modules.Subscriptions.Application.Contracts;

/// <summary>
/// Representa o estado de acesso pago (entitlement) de um usuário consultado no servidor.
/// </summary>
/// <param name="HasActiveAccess">Indica se o usuário possui assinatura válida com acesso liberado aos recursos pagos.</param>
/// <param name="PlanCode">Código identificador do plano contratado, quando houver assinatura vigente.</param>
/// <param name="CurrentPeriodEndUtc">Data e hora em UTC do término do ciclo pago atual, quando aplicável.</param>
public sealed record SubscriptionAccessDto(
  bool HasActiveAccess,
  string? PlanCode,
  DateTimeOffset? CurrentPeriodEndUtc);

