namespace Liturg.UI.Razor.Models;

/// <summary>
/// Modelo imutável de opção de plano de assinatura exibido no paywall do Assistente.
/// </summary>
/// <param name="PlanCode">Código interno do plano (ex.: <c>liturg_mensal</c> ou <c>liturg_anual</c>).</param>
/// <param name="DisplayName">Nome editorial em Português do plano.</param>
/// <param name="BillingInterval">Periodicidade da cobrança (<c>month</c> ou <c>year</c>).</param>
/// <param name="FormattedPrice">Preço formatado para exibição ao usuário (ex.: <c>R$ 17,90</c>).</param>
/// <param name="IntervalSuffix">Sufixo editorial da periodicidade (ex.: <c>/mês</c> ou <c>/ano</c>).</param>
/// <param name="TrialDays">Quantidade de dias de degustação gratuita (<c>0</c> quando não houver).</param>
/// <param name="IsHighlighted">Indica se o plano possui destaque visual discreto.</param>
/// <param name="SavingsLabel">Rótulo opcional de economia comparativa (ex.: <c>Economize 20%</c>).</param>
public sealed record SubscriptionPlanOptionModel(
  string PlanCode,
  string DisplayName,
  string BillingInterval,
  string FormattedPrice,
  string IntervalSuffix,
  int TrialDays = 0,
  bool IsHighlighted = false,
  string? SavingsLabel = null);
