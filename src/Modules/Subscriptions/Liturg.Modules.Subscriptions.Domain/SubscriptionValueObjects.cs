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
