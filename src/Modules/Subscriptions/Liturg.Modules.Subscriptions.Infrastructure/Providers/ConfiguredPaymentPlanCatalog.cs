using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;
using Microsoft.Extensions.Options;

namespace Liturg.Modules.Subscriptions.Infrastructure.Providers;

/// <summary>
/// Implementação do catálogo estático de planos de assinatura baseada em <see cref="SubscriptionsOptions"/> (ADR-0049).
/// </summary>
public sealed class ConfiguredPaymentPlanCatalog(IOptions<SubscriptionsOptions> options) : IPaymentPlanCatalog
{
  /// <inheritdoc />
  public bool IsProviderEnabled(SubscriptionProvider provider) =>
    provider switch
    {
      SubscriptionProvider.Stripe => options.Value.Stripe.Enabled,
      _ => false
    };

  /// <inheritdoc />
  public IReadOnlyList<SubscriptionPlanOption> ListEnabledPlans(SubscriptionProvider provider)
  {
    if (!IsProviderEnabled(provider))
    {
      return [];
    }

    return provider switch
    {
      SubscriptionProvider.Stripe => BuildStripePlans(options.Value.Stripe)
        .Select(entry => entry.Option)
        .ToList(),
      _ => []
    };
  }

  /// <inheritdoc />
  public Result<ResolvedPaymentPlan> ResolvePlan(SubscriptionProvider provider, PlanCode planCode)
  {
    if (!IsProviderEnabled(provider))
    {
      return Result.Failure<ResolvedPaymentPlan>(SubscriptionErrors.ProviderUnavailable);
    }

    if (provider != SubscriptionProvider.Stripe)
    {
      return Result.Failure<ResolvedPaymentPlan>(SubscriptionErrors.ProviderUnavailable);
    }

    var match = BuildStripePlans(options.Value.Stripe)
      .FirstOrDefault(entry => string.Equals(
        entry.Option.PlanCode.Value,
        planCode.Value,
        StringComparison.OrdinalIgnoreCase));

    return match is null
      ? Result.Failure<ResolvedPaymentPlan>(SubscriptionErrors.PlanNotFound)
      : Result.Success(match);
  }

  /// <inheritdoc />
  public PlanCode? ResolvePlanCodeByPriceId(SubscriptionProvider provider, string providerPriceId)
  {
    if (provider != SubscriptionProvider.Stripe || string.IsNullOrWhiteSpace(providerPriceId))
    {
      return null;
    }

    var normalizedPriceId = providerPriceId.Trim();
    var match = BuildStripePlans(options.Value.Stripe)
      .FirstOrDefault(entry => string.Equals(
        entry.ProviderPriceId,
        normalizedPriceId,
        StringComparison.Ordinal));

    return match?.Option.PlanCode;
  }

  private static IReadOnlyList<ResolvedPaymentPlan> BuildStripePlans(StripeSubscriptionOptions stripe)
  {
    var results = new List<ResolvedPaymentPlan>(stripe.Plans.Count);
    foreach (var item in stripe.Plans)
    {
      if (!item.Enabled)
      {
        continue;
      }

      var priceId = stripe.ResolvePlanPriceId(item);
      if (string.IsNullOrWhiteSpace(priceId))
      {
        continue;
      }

      if (!TryParseInterval(item.BillingInterval, out var interval))
      {
        continue;
      }

      var planCodeResult = PlanCode.Create(item.PlanCode);
      if (planCodeResult.IsFailure)
      {
        continue;
      }

      var trialDays = item.TrialDays ?? stripe.TrialDays;
      var optionResult = SubscriptionPlanOption.Create(
        planCodeResult.Value,
        item.DisplayName,
        interval,
        item.AmountCents,
        item.Currency,
        trialDays,
        item.IsHighlighted);

      if (optionResult.IsFailure)
      {
        continue;
      }

      results.Add(new ResolvedPaymentPlan(optionResult.Value, priceId));
    }

    return results;
  }

  private static bool TryParseInterval(string? rawInterval, out SubscriptionBillingInterval interval)
  {
    switch (rawInterval?.Trim().ToLowerInvariant())
    {
      case "month" or "monthly":
        interval = SubscriptionBillingInterval.Month;
        return true;
      case "year" or "annual" or "yearly":
        interval = SubscriptionBillingInterval.Year;
        return true;
      default:
        interval = default;
        return false;
    }
  }
}
