using Liturg.Modules.Subscriptions.Domain;
using Liturg.Modules.Subscriptions.Infrastructure.Providers;
using Microsoft.Extensions.Options;

namespace Liturg.Tests.Unit.Subscriptions;

/// <summary>
/// Testa a resolução de planos e visibilidade de catálogo em <see cref="ConfiguredPaymentPlanCatalog"/> (ADR-0049).
/// </summary>
public sealed class ConfiguredPaymentPlanCatalogTests
{
  [Fact]
  public void ListEnabledPlans_and_ResolvePlan_return_only_enabled_plans_with_resolved_price_id()
  {
    var options = Options.Create(new SubscriptionsOptions
    {
      Stripe = new StripeSubscriptionOptions
      {
        Enabled = true,
        PriceMonthly = "price_monthly_env",
        PriceAnnual = "price_annual_env",
        TrialDays = 7,
        Plans =
        [
          new StripePlanCatalogItemOptions
          {
            PlanCode = "liturg_mensal",
            DisplayName = "Plano Mensal",
            BillingInterval = "month",
            AmountCents = 1490,
            Currency = "BRL",
            IsHighlighted = false,
            Enabled = true
          },
          new StripePlanCatalogItemOptions
          {
            PlanCode = "liturg_anual",
            DisplayName = "Plano Anual",
            BillingInterval = "year",
            AmountCents = 14900,
            Currency = "brl",
            PriceId = "price_annual_override",
            TrialDays = 14,
            IsHighlighted = true,
            Enabled = true
          },
          new StripePlanCatalogItemOptions
          {
            PlanCode = "liturg_desabilitado",
            DisplayName = "Desabilitado",
            BillingInterval = "month",
            AmountCents = 990,
            Currency = "BRL",
            PriceId = "price_disabled",
            Enabled = false
          },
          new StripePlanCatalogItemOptions
          {
            PlanCode = "liturg_sem_preco",
            DisplayName = "Sem Preço",
            BillingInterval = "week",
            AmountCents = 500,
            Currency = "BRL",
            Enabled = true
          }
        ]
      }
    });

    var catalog = new ConfiguredPaymentPlanCatalog(options);

    Assert.True(catalog.IsProviderEnabled(SubscriptionProvider.Stripe));
    Assert.False(catalog.IsProviderEnabled(SubscriptionProvider.GooglePlay));

    var plans = catalog.ListEnabledPlans(SubscriptionProvider.Stripe);
    Assert.Equal(2, plans.Count);

    var monthly = plans[0];
    Assert.Equal("liturg_mensal", monthly.PlanCode.Value);
    Assert.Equal(SubscriptionBillingInterval.Month, monthly.BillingInterval);
    Assert.Equal(1490, monthly.AmountCents);
    Assert.Equal("BRL", monthly.Currency);
    Assert.Equal(7, monthly.TrialDays);
    Assert.False(monthly.IsHighlighted);

    var annual = plans[1];
    Assert.Equal("liturg_anual", annual.PlanCode.Value);
    Assert.Equal(SubscriptionBillingInterval.Year, annual.BillingInterval);
    Assert.Equal(14900, annual.AmountCents);
    Assert.Equal("BRL", annual.Currency);
    Assert.Equal(14, annual.TrialDays);
    Assert.True(annual.IsHighlighted);

    var resolvedMonthly = catalog.ResolvePlan(SubscriptionProvider.Stripe, PlanCode.Create("LITURG_MENSAL").Value);
    Assert.True(resolvedMonthly.IsSuccess);
    Assert.Equal("price_monthly_env", resolvedMonthly.Value.ProviderPriceId);

    var resolvedAnnual = catalog.ResolvePlan(SubscriptionProvider.Stripe, PlanCode.Create("liturg_anual").Value);
    Assert.True(resolvedAnnual.IsSuccess);
    Assert.Equal("price_annual_override", resolvedAnnual.Value.ProviderPriceId);

    var missing = catalog.ResolvePlan(SubscriptionProvider.Stripe, PlanCode.Create("liturg_desabilitado").Value);
    Assert.True(missing.IsFailure);
    Assert.Equal(SubscriptionErrors.PlanNotFound.Code, missing.Error.Code);
  }

  [Fact]
  public void Disabled_provider_returns_empty_list_and_provider_unavailable_on_resolve()
  {
    var options = Options.Create(new SubscriptionsOptions
    {
      Stripe = new StripeSubscriptionOptions
      {
        Enabled = false,
        PriceMonthly = "price_monthly_env",
        Plans =
        [
          new StripePlanCatalogItemOptions
          {
            PlanCode = "liturg_mensal",
            DisplayName = "Plano Mensal",
            BillingInterval = "month",
            AmountCents = 1490,
            Currency = "BRL",
            Enabled = true
          }
        ]
      }
    });

    var catalog = new ConfiguredPaymentPlanCatalog(options);

    Assert.False(catalog.IsProviderEnabled(SubscriptionProvider.Stripe));
    Assert.Empty(catalog.ListEnabledPlans(SubscriptionProvider.Stripe));

    var resolved = catalog.ResolvePlan(SubscriptionProvider.Stripe, PlanCode.Create("liturg_mensal").Value);
    Assert.True(resolved.IsFailure);
    Assert.Equal(SubscriptionErrors.ProviderUnavailable.Code, resolved.Error.Code);
  }
}
