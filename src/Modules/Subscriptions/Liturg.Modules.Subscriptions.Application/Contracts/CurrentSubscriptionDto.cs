using Liturg.Modules.Subscriptions.Domain;

namespace Liturg.Modules.Subscriptions.Application.Contracts;

/// <summary>
/// Representa o estado detalhado da assinatura de um usuário para exibição de interface (paywall e ocultação de anúncios).
/// </summary>
/// <param name="HasActiveAccess">Indica se o usuário possui entitlement ativo no instante da consulta.</param>
/// <param name="Status">Estado atual da assinatura, ou <c>null</c> quando o usuário nunca assinou.</param>
/// <param name="Provider">Provedor onde a assinatura está registrada, quando aplicável.</param>
/// <param name="PlanCode">Código do plano contratado, quando aplicável.</param>
/// <param name="CurrentPeriodEndUtc">Data e hora em UTC do término do ciclo pago atual.</param>
/// <param name="UpdatedAtUtc">Data e hora em UTC da última atualização da assinatura.</param>
public sealed record CurrentSubscriptionDto(
  bool HasActiveAccess,
  SubscriptionStatus? Status,
  SubscriptionProvider? Provider,
  string? PlanCode,
  DateTimeOffset? CurrentPeriodEndUtc,
  DateTimeOffset? UpdatedAtUtc)
{
  /// <summary>
  /// Constrói o DTO de estado para um usuário sem nenhuma assinatura registrada.
  /// </summary>
  public static CurrentSubscriptionDto None() =>
    new(false, null, null, null, null, null);

  /// <summary>
  /// Mapeia uma entidade <see cref="Subscription"/> avaliada no instante UTC informado.
  /// </summary>
  /// <param name="subscription">Assinatura persistida.</param>
  /// <param name="utcNow">Instante de referência em UTC.</param>
  public static CurrentSubscriptionDto FromDomain(Subscription subscription, DateTimeOffset utcNow) =>
    new(
      subscription.HasActiveAccessAt(utcNow),
      subscription.Status,
      subscription.Provider,
      subscription.PlanCode.Value,
      subscription.CurrentPeriodEndUtc,
      subscription.UpdatedAtUtc);
}
