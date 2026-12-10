using System.Globalization;
using Liturg.Modules.Subscriptions.Domain;

namespace Liturg.Modules.Subscriptions.Application.Contracts;

/// <summary>
/// Representação de um plano de assinatura disponível no catálogo público sem expor identificadores internos de preço do provedor.
/// </summary>
/// <param name="PlanCode">Código interno do plano no domínio LITURG (ex.: <c>liturg_mensal</c>).</param>
/// <param name="DisplayName">Nome editorial em Português exibido ao usuário.</param>
/// <param name="BillingInterval">Periodicidade da cobrança (<c>month</c> ou <c>year</c>).</param>
/// <param name="AmountCents">Valor de exibição em centavos.</param>
/// <param name="Currency">Código ISO-4217 da moeda em maiúsculas (ex.: <c>BRL</c>).</param>
/// <param name="FormattedPrice">Valor formatado para exibição ao usuário (ex.: <c>R$ 14,90</c>).</param>
/// <param name="TrialDays">Quantidade de dias de degustação gratuita (<c>0</c> quando não aplicável).</param>
/// <param name="IsHighlighted">Indica se o plano deve receber destaque visual no paywall.</param>
public sealed record SubscriptionPlanDto(
  string PlanCode,
  string DisplayName,
  string BillingInterval,
  int AmountCents,
  string Currency,
  string FormattedPrice,
  int TrialDays,
  bool IsHighlighted)
{
  private static readonly CultureInfo PtBrCulture = CultureInfo.GetCultureInfo("pt-BR");

  /// <summary>
  /// Constrói um <see cref="SubscriptionPlanDto"/> a partir de uma opção validada de domínio.
  /// </summary>
  /// <param name="option">Opção de plano do domínio.</param>
  /// <returns>DTO pronto para exposição pela camada de aplicação/API.</returns>
  public static SubscriptionPlanDto FromDomain(SubscriptionPlanOption option)
  {
    ArgumentNullException.ThrowIfNull(option);

    var interval = option.BillingInterval switch
    {
      SubscriptionBillingInterval.Month => "month",
      SubscriptionBillingInterval.Year => "year",
      _ => "month"
    };

    return new SubscriptionPlanDto(
      option.PlanCode.Value,
      option.DisplayName,
      interval,
      option.AmountCents,
      option.Currency,
      FormatPrice(option.AmountCents, option.Currency),
      option.TrialDays,
      option.IsHighlighted);
  }

  private static string FormatPrice(int amountCents, string currency)
  {
    var amount = amountCents / 100m;
    return string.Equals(currency, "BRL", StringComparison.OrdinalIgnoreCase)
      ? $"R$ {amount.ToString("N2", PtBrCulture)}"
      : $"{currency.ToUpperInvariant()} {amount.ToString("N2", CultureInfo.InvariantCulture)}";
  }
}

/// <summary>
/// Catálogo público de planos habilitados para contratação na Web.
/// </summary>
/// <param name="IsWebCheckoutEnabled">Indica se o gateway Web está habilitado e com ao menos um plano configurável.</param>
/// <param name="Provider">Provedor ativo para contratação Web (ex.: <c>stripe</c>).</param>
/// <param name="Plans">Lista ordenada de planos habilitados para contratação.</param>
public sealed record SubscriptionPlansCatalogDto(
  bool IsWebCheckoutEnabled,
  string Provider,
  IReadOnlyList<SubscriptionPlanDto> Plans);
