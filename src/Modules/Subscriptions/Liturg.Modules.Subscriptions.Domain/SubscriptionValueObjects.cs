using Liturg.SharedKernel;

namespace Liturg.Modules.Subscriptions.Domain;

/// <summary>
/// Código identificador de um plano de assinatura (ex.: <c>liturg_mensal</c>, <c>liturg_anual</c>).
/// </summary>
public readonly record struct PlanCode
{
  /// <summary>
  /// Comprimento máximo aceito para o código de plano.
  /// </summary>
  public const int MaxLength = 64;

  /// <summary>
  /// Valor normalizado do código do plano.
  /// </summary>
  public string Value { get; }

  private PlanCode(string value) => Value = value;

  /// <summary>
  /// Cria e valida um <see cref="PlanCode"/>.
  /// </summary>
  /// <param name="rawValue">Código bruto do plano.</param>
  /// <returns>Um <see cref="Result{T}"/> com o código validado ou erro de validação.</returns>
  public static Result<PlanCode> Create(string? rawValue)
  {
    if (string.IsNullOrWhiteSpace(rawValue))
    {
      return Result.Failure<PlanCode>(SubscriptionErrors.InvalidPlanCode);
    }

    var trimmed = rawValue.Trim();
    if (trimmed.Length > MaxLength)
    {
      return Result.Failure<PlanCode>(SubscriptionErrors.InvalidPlanCode);
    }

    return Result.Success(new PlanCode(trimmed));
  }

  /// <inheritdoc />
  public override string ToString() => Value;
}

/// <summary>
/// Identificador único da assinatura no provedor externo (ex.: <c>sub_...</c> no Stripe ou purchase token/order id).
/// </summary>
public readonly record struct ExternalSubscriptionId
{
  /// <summary>
  /// Comprimento máximo aceito para o identificador externo.
  /// </summary>
  public const int MaxLength = 200;

  /// <summary>
  /// Valor normalizado do identificador externo.
  /// </summary>
  public string Value { get; }

  private ExternalSubscriptionId(string value) => Value = value;

  /// <summary>
  /// Cria e valida um <see cref="ExternalSubscriptionId"/>.
  /// </summary>
  /// <param name="rawValue">Identificador externo bruto.</param>
  /// <returns>Um <see cref="Result{T}"/> com o identificador validado ou erro de validação.</returns>
  public static Result<ExternalSubscriptionId> Create(string? rawValue)
  {
    if (string.IsNullOrWhiteSpace(rawValue))
    {
      return Result.Failure<ExternalSubscriptionId>(SubscriptionErrors.InvalidExternalSubscriptionId);
    }

    var trimmed = rawValue.Trim();
    if (trimmed.Length > MaxLength)
    {
      return Result.Failure<ExternalSubscriptionId>(SubscriptionErrors.InvalidExternalSubscriptionId);
    }

    return Result.Success(new ExternalSubscriptionId(trimmed));
  }

  /// <inheritdoc />
  public override string ToString() => Value;
}

/// <summary>
/// Token, recibo ou identificador de sessão de checkout enviado pelo cliente para verificação pós-compra.
/// </summary>
public readonly record struct ReceiptToken
{
  /// <summary>
  /// Comprimento máximo aceito para o recibo/token de compra.
  /// </summary>
  public const int MaxLength = 4096;

  /// <summary>
  /// Valor normalizado do token de compra.
  /// </summary>
  public string Value { get; }

  private ReceiptToken(string value) => Value = value;

  /// <summary>
  /// Cria e valida um <see cref="ReceiptToken"/>.
  /// </summary>
  /// <param name="rawValue">Token ou recibo bruto.</param>
  /// <returns>Um <see cref="Result{T}"/> com o token validado ou erro de validação.</returns>
  public static Result<ReceiptToken> Create(string? rawValue)
  {
    if (string.IsNullOrWhiteSpace(rawValue))
    {
      return Result.Failure<ReceiptToken>(SubscriptionErrors.InvalidReceiptToken);
    }

    var trimmed = rawValue.Trim();
    if (trimmed.Length > MaxLength)
    {
      return Result.Failure<ReceiptToken>(SubscriptionErrors.InvalidReceiptToken);
    }

    return Result.Success(new ReceiptToken(trimmed));
  }

  /// <inheritdoc />
  public override string ToString() => Value;
}

/// <summary>
/// Representa o limite de vigência em UTC de um ciclo pago de assinatura.
/// </summary>
public readonly record struct SubscriptionPeriod
{
  /// <summary>
  /// Data e hora em UTC de encerramento do período vigente.
  /// </summary>
  public DateTimeOffset CurrentPeriodEndUtc { get; }

  private SubscriptionPeriod(DateTimeOffset currentPeriodEndUtc) =>
    CurrentPeriodEndUtc = currentPeriodEndUtc.ToUniversalTime();

  /// <summary>
  /// Cria um período de assinatura garantindo que a data informada é válida.
  /// </summary>
  /// <param name="currentPeriodEndUtc">Instante de término do ciclo pago.</param>
  /// <returns>Um <see cref="Result{T}"/> com o período validado ou erro de validação.</returns>
  public static Result<SubscriptionPeriod> Create(DateTimeOffset currentPeriodEndUtc)
  {
    if (currentPeriodEndUtc == default)
    {
      return Result.Failure<SubscriptionPeriod>(SubscriptionErrors.InvalidPeriod);
    }

    return Result.Success(new SubscriptionPeriod(currentPeriodEndUtc));
  }

  /// <summary>
  /// Indica se o período ainda está vigente no instante UTC informado.
  /// </summary>
  /// <param name="utcNow">Instante de referência em UTC.</param>
  public bool IsActiveAt(DateTimeOffset utcNow) => CurrentPeriodEndUtc > utcNow.ToUniversalTime();
}

/// <summary>
/// Identificador único do cliente de cobrança no provedor externo (ex.: <c>cus_...</c> na Stripe).
/// </summary>
public readonly record struct ExternalCustomerId
{
  /// <summary>
  /// Comprimento máximo aceito para o identificador externo de cliente.
  /// </summary>
  public const int MaxLength = 200;

  /// <summary>
  /// Valor normalizado do identificador externo de cliente.
  /// </summary>
  public string Value { get; }

  private ExternalCustomerId(string value) => Value = value;

  /// <summary>
  /// Cria e valida um <see cref="ExternalCustomerId"/>.
  /// </summary>
  /// <param name="rawValue">Identificador bruto retornado pelo provedor.</param>
  /// <returns>Um <see cref="Result{T}"/> com o identificador validado ou erro de validação.</returns>
  public static Result<ExternalCustomerId> Create(string? rawValue)
  {
    if (string.IsNullOrWhiteSpace(rawValue))
    {
      return Result.Failure<ExternalCustomerId>(SubscriptionErrors.InvalidExternalCustomerId);
    }

    var trimmed = rawValue.Trim();
    if (trimmed.Length > MaxLength)
    {
      return Result.Failure<ExternalCustomerId>(SubscriptionErrors.InvalidExternalCustomerId);
    }

    return Result.Success(new ExternalCustomerId(trimmed));
  }

  /// <inheritdoc />
  public override string ToString() => Value;
}

/// <summary>
/// URL segura (HTTPS) da sessão de checkout hospedada pelo provedor de pagamento.
/// </summary>
public readonly record struct CheckoutSessionUrl
{
  /// <summary>
  /// Comprimento máximo aceito para a URL de checkout.
  /// </summary>
  public const int MaxLength = 2048;

  /// <summary>
  /// Endereço absoluto HTTPS da sessão de checkout.
  /// </summary>
  public string Value { get; }

  private CheckoutSessionUrl(string value) => Value = value;

  /// <summary>
  /// Cria e valida uma <see cref="CheckoutSessionUrl"/> exigindo URI absoluta no esquema HTTPS.
  /// </summary>
  /// <param name="rawValue">URL bruta retornada pelo provedor.</param>
  /// <returns>Um <see cref="Result{T}"/> com a URL validada ou erro de validação.</returns>
  public static Result<CheckoutSessionUrl> Create(string? rawValue)
  {
    if (string.IsNullOrWhiteSpace(rawValue))
    {
      return Result.Failure<CheckoutSessionUrl>(SubscriptionErrors.InvalidCheckoutSessionUrl);
    }

    var trimmed = rawValue.Trim();
    if (trimmed.Length > MaxLength
        || !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
        || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
    {
      return Result.Failure<CheckoutSessionUrl>(SubscriptionErrors.InvalidCheckoutSessionUrl);
    }

    return Result.Success(new CheckoutSessionUrl(trimmed));
  }

  /// <inheritdoc />
  public override string ToString() => Value;
}

/// <summary>
/// URL segura (HTTPS) da sessão do portal de autogestão de assinatura do provedor de pagamento.
/// </summary>
public readonly record struct BillingPortalUrl
{
  /// <summary>
  /// Comprimento máximo aceito para a URL do portal do assinante.
  /// </summary>
  public const int MaxLength = 2048;

  /// <summary>
  /// Endereço absoluto HTTPS do portal de cobrança.
  /// </summary>
  public string Value { get; }

  private BillingPortalUrl(string value) => Value = value;

  /// <summary>
  /// Cria e valida uma <see cref="BillingPortalUrl"/> exigindo URI absoluta no esquema HTTPS.
  /// </summary>
  /// <param name="rawValue">URL bruta retornada pelo provedor.</param>
  /// <returns>Um <see cref="Result{T}"/> com a URL validada ou erro de validação.</returns>
  public static Result<BillingPortalUrl> Create(string? rawValue)
  {
    if (string.IsNullOrWhiteSpace(rawValue))
    {
      return Result.Failure<BillingPortalUrl>(SubscriptionErrors.InvalidBillingPortalUrl);
    }

    var trimmed = rawValue.Trim();
    if (trimmed.Length > MaxLength
        || !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
        || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
    {
      return Result.Failure<BillingPortalUrl>(SubscriptionErrors.InvalidBillingPortalUrl);
    }

    return Result.Success(new BillingPortalUrl(trimmed));
  }

  /// <inheritdoc />
  public override string ToString() => Value;
}

/// <summary>
/// Periodicidade de cobrança recorrente de um plano de assinatura.
/// </summary>
public enum SubscriptionBillingInterval
{
  /// <summary>
  /// Cobrança mensal recorrente.
  /// </summary>
  Month = 1,

  /// <summary>
  /// Cobrança anual recorrente.
  /// </summary>
  Year = 2
}

/// <summary>
/// Metadados validados de uma opção de plano disponível para contratação no catálogo de assinaturas (ADR-0049).
/// </summary>
public sealed record SubscriptionPlanOption
{
  /// <summary>
  /// Comprimento máximo aceito para o nome editorial do plano.
  /// </summary>
  public const int MaxDisplayNameLength = 120;

  /// <summary>
  /// Código identificador do plano no domínio LITURG.
  /// </summary>
  public PlanCode PlanCode { get; }

  /// <summary>
  /// Nome editorial em Português exibido no paywall e na gestão de conta.
  /// </summary>
  public string DisplayName { get; }

  /// <summary>
  /// Periodicidade de cobrança recorrente.
  /// </summary>
  public SubscriptionBillingInterval BillingInterval { get; }

  /// <summary>
  /// Valor de exibição em centavos (ex.: <c>1490</c> para R$ 14,90).
  /// </summary>
  public int AmountCents { get; }

  /// <summary>
  /// Código ISO-4217 em maiúsculas da moeda de exibição (ex.: <c>BRL</c>).
  /// </summary>
  public string Currency { get; }

  /// <summary>
  /// Quantidade de dias de degustação gratuita (<c>0</c> quando não há período de teste).
  /// </summary>
  public int TrialDays { get; }

  /// <summary>
  /// Indica se o plano deve receber destaque visual no paywall.
  /// </summary>
  public bool IsHighlighted { get; }

  private SubscriptionPlanOption(
    PlanCode planCode,
    string displayName,
    SubscriptionBillingInterval billingInterval,
    int amountCents,
    string currency,
    int trialDays,
    bool isHighlighted)
  {
    PlanCode = planCode;
    DisplayName = displayName;
    BillingInterval = billingInterval;
    AmountCents = amountCents;
    Currency = currency;
    TrialDays = trialDays;
    IsHighlighted = isHighlighted;
  }

  /// <summary>
  /// Cria e valida uma opção de plano do catálogo de assinaturas.
  /// </summary>
  /// <param name="planCode">Código do plano no domínio.</param>
  /// <param name="displayName">Nome editorial para exibição.</param>
  /// <param name="billingInterval">Periodicidade da cobrança.</param>
  /// <param name="amountCents">Valor em centavos (deve ser maior que zero).</param>
  /// <param name="currency">Código ISO-4217 de 3 letras (ex.: <c>BRL</c>).</param>
  /// <param name="trialDays">Dias de degustação (não negativo).</param>
  /// <param name="isHighlighted">Se o plano tem destaque visual no paywall.</param>
  /// <returns>Um <see cref="Result{T}"/> com a opção validada ou erro de validação.</returns>
  public static Result<SubscriptionPlanOption> Create(
    PlanCode planCode,
    string? displayName,
    SubscriptionBillingInterval billingInterval,
    int amountCents,
    string? currency,
    int trialDays,
    bool isHighlighted)
  {
    if (string.IsNullOrWhiteSpace(planCode.Value))
    {
      return Result.Failure<SubscriptionPlanOption>(SubscriptionErrors.InvalidPlanCode);
    }

    if (string.IsNullOrWhiteSpace(displayName))
    {
      return Result.Failure<SubscriptionPlanOption>(SubscriptionErrors.InvalidPlanOption);
    }

    var trimmedDisplayName = displayName.Trim();
    if (trimmedDisplayName.Length > MaxDisplayNameLength)
    {
      return Result.Failure<SubscriptionPlanOption>(SubscriptionErrors.InvalidPlanOption);
    }

    if (!Enum.IsDefined(billingInterval))
    {
      return Result.Failure<SubscriptionPlanOption>(SubscriptionErrors.InvalidPlanOption);
    }

    if (amountCents <= 0)
    {
      return Result.Failure<SubscriptionPlanOption>(SubscriptionErrors.InvalidPlanOption);
    }

    if (string.IsNullOrWhiteSpace(currency))
    {
      return Result.Failure<SubscriptionPlanOption>(SubscriptionErrors.InvalidPlanOption);
    }

    var normalizedCurrency = currency.Trim().ToUpperInvariant();
    if (normalizedCurrency.Length != 3 || !normalizedCurrency.All(char.IsAsciiLetterUpper))
    {
      return Result.Failure<SubscriptionPlanOption>(SubscriptionErrors.InvalidPlanOption);
    }

    if (trialDays < 0)
    {
      return Result.Failure<SubscriptionPlanOption>(SubscriptionErrors.InvalidPlanOption);
    }

    return Result.Success(new SubscriptionPlanOption(
      planCode,
      trimmedDisplayName,
      billingInterval,
      amountCents,
      normalizedCurrency,
      trialDays,
      isHighlighted));
  }
}
