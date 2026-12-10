using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Subscriptions.Application;

/// <summary>
/// Consulta os planos de assinatura habilitados para contratação na Web sem expor identificadores internos de preço do provedor (ADR-0049).
/// </summary>
public sealed class ListSubscriptionPlansQuery(IPaymentPlanCatalog planCatalog)
{
  /// <summary>
  /// Retorna o catálogo de planos habilitados para o gateway Web padrão (Stripe).
  /// </summary>
  /// <returns>Um <see cref="Result{T}"/> com o catálogo de planos disponíveis.</returns>
  public Result<SubscriptionPlansCatalogDto> Execute()
  {
    var providerEnabled = planCatalog.IsProviderEnabled(SubscriptionProvider.Stripe);
    var domainPlans = providerEnabled
      ? planCatalog.ListEnabledPlans(SubscriptionProvider.Stripe)
      : [];

    var plans = domainPlans
      .Select(SubscriptionPlanDto.FromDomain)
      .ToList();

    return Result.Success(new SubscriptionPlansCatalogDto(
      IsWebCheckoutEnabled: providerEnabled && plans.Count > 0,
      Provider: "stripe",
      Plans: plans));
  }
}
