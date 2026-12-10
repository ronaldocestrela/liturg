using Liturg.SharedKernel;

namespace Liturg.Modules.Subscriptions.Domain;

/// <summary>
/// Agregado que vincula uma conta LITURG ao seu identificador de cliente em um provedor de pagamento externo (ADR-0049).
/// </summary>
public sealed class BillingCustomer
{
  /// <summary>
  /// Identificador único do registro de cliente de cobrança no LITURG.
  /// </summary>
  public Guid Id { get; }

  /// <summary>
  /// Identificador da conta LITURG proprietária.
  /// </summary>
  public Guid UserId { get; }

  /// <summary>
  /// Provedor de pagamento onde o cliente foi registrado.
  /// </summary>
  public SubscriptionProvider Provider { get; }

  /// <summary>
  /// Identificador do cliente no provedor externo (ex.: <c>cus_...</c> na Stripe).
  /// </summary>
  public ExternalCustomerId ExternalCustomerId { get; private set; }

  /// <summary>
  /// Data e hora em UTC da criação do vínculo.
  /// </summary>
  public DateTimeOffset CreatedAtUtc { get; }

  /// <summary>
  /// Data e hora em UTC da última atualização do vínculo.
  /// </summary>
  public DateTimeOffset UpdatedAtUtc { get; private set; }

  private BillingCustomer(
    Guid id,
    Guid userId,
    SubscriptionProvider provider,
    ExternalCustomerId externalCustomerId,
    DateTimeOffset createdAtUtc,
    DateTimeOffset updatedAtUtc)
  {
    Id = id;
    UserId = userId;
    Provider = provider;
    ExternalCustomerId = externalCustomerId;
    CreatedAtUtc = createdAtUtc.ToUniversalTime();
    UpdatedAtUtc = updatedAtUtc.ToUniversalTime();
  }

  /// <summary>
  /// Cria um novo vínculo de cliente de cobrança validando as invariantes de domínio.
  /// </summary>
  /// <param name="userId">Identificador da conta LITURG.</param>
  /// <param name="provider">Provedor de pagamento.</param>
  /// <param name="externalCustomerId">Identificador externo do cliente no provedor.</param>
  /// <param name="utcNow">Instante atual em UTC.</param>
  /// <returns>Um <see cref="Result{T}"/> com o agregado criado ou erro de validação.</returns>
  public static Result<BillingCustomer> Create(
    Guid userId,
    SubscriptionProvider provider,
    ExternalCustomerId externalCustomerId,
    DateTimeOffset utcNow)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<BillingCustomer>(SubscriptionErrors.InvalidUserId);
    }

    if (!Enum.IsDefined(provider))
    {
      return Result.Failure<BillingCustomer>(SubscriptionErrors.InvalidProvider);
    }

    if (string.IsNullOrWhiteSpace(externalCustomerId.Value))
    {
      return Result.Failure<BillingCustomer>(SubscriptionErrors.InvalidExternalCustomerId);
    }

    var now = utcNow.ToUniversalTime();
    return Result.Success(new BillingCustomer(
      Guid.NewGuid(),
      userId,
      provider,
      externalCustomerId,
      now,
      now));
  }

  /// <summary>
  /// Reidrata um cliente de cobrança previamente persistido no repositório.
  /// </summary>
  public static BillingCustomer Rehydrate(
    Guid id,
    Guid userId,
    SubscriptionProvider provider,
    ExternalCustomerId externalCustomerId,
    DateTimeOffset createdAtUtc,
    DateTimeOffset updatedAtUtc) =>
    new(
      id,
      userId,
      provider,
      externalCustomerId,
      createdAtUtc,
      updatedAtUtc);

  /// <summary>
  /// Atualiza o identificador externo do cliente de cobrança mantendo o histórico temporal em UTC.
  /// </summary>
  /// <param name="externalCustomerId">Novo identificador externo validado.</param>
  /// <param name="utcNow">Instante da atualização em UTC.</param>
  public void UpdateExternalCustomerId(ExternalCustomerId externalCustomerId, DateTimeOffset utcNow)
  {
    ExternalCustomerId = externalCustomerId;
    UpdatedAtUtc = utcNow.ToUniversalTime();
  }
}
