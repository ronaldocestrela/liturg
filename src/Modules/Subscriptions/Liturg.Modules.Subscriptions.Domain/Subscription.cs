using Liturg.SharedKernel;

namespace Liturg.Modules.Subscriptions.Domain;

/// <summary>
/// Agregado raiz que representa a assinatura e o entitlement de uma conta LITURG (ADR-0034).
/// </summary>
public sealed class Subscription
{
  /// <summary>
  /// Identificador único da assinatura no LITURG.
  /// </summary>
  public Guid Id { get; }

  /// <summary>
  /// Identificador da conta de usuário proprietária da assinatura.
  /// </summary>
  public Guid UserId { get; }

  /// <summary>
  /// Código do plano contratado.
  /// </summary>
  public PlanCode PlanCode { get; private set; }

  /// <summary>
  /// Estado atual do ciclo de vida da assinatura.
  /// </summary>
  public SubscriptionStatus Status { get; private set; }

  /// <summary>
  /// Provedor de pagamento onde a assinatura foi originada.
  /// </summary>
  public SubscriptionProvider Provider { get; }

  /// <summary>
  /// Identificador da assinatura no provedor externo.
  /// </summary>
  public ExternalSubscriptionId ExternalSubscriptionId { get; }

  /// <summary>
  /// Data e hora em UTC de encerramento do ciclo pago atual.
  /// </summary>
  public DateTimeOffset CurrentPeriodEndUtc { get; private set; }

  /// <summary>
  /// Data e hora em UTC de criação do registro.
  /// </summary>
  public DateTimeOffset CreatedAtUtc { get; }

  /// <summary>
  /// Data e hora em UTC da última atualização de estado.
  /// </summary>
  public DateTimeOffset UpdatedAtUtc { get; private set; }

  private Subscription(
    Guid id,
    Guid userId,
    PlanCode planCode,
    SubscriptionStatus status,
    SubscriptionProvider provider,
    ExternalSubscriptionId externalSubscriptionId,
    DateTimeOffset currentPeriodEndUtc,
    DateTimeOffset createdAtUtc,
    DateTimeOffset updatedAtUtc)
  {
    Id = id;
    UserId = userId;
    PlanCode = planCode;
    Status = status;
    Provider = provider;
    ExternalSubscriptionId = externalSubscriptionId;
    CurrentPeriodEndUtc = currentPeriodEndUtc.ToUniversalTime();
    CreatedAtUtc = createdAtUtc.ToUniversalTime();
    UpdatedAtUtc = updatedAtUtc.ToUniversalTime();
  }

  /// <summary>
  /// Cria uma nova assinatura validando invariantes de domínio.
  /// </summary>
  /// <param name="userId">Identificador do usuário proprietário.</param>
  /// <param name="planCode">Código do plano contratado.</param>
  /// <param name="status">Estado inicial confirmado pelo provedor.</param>
  /// <param name="provider">Provedor de pagamento.</param>
  /// <param name="externalSubscriptionId">Identificador externo da assinatura.</param>
  /// <param name="period">Período de vigência da assinatura.</param>
  /// <param name="utcNow">Instante atual em UTC.</param>
  /// <returns>Um <see cref="Result{T}"/> com a assinatura criada ou erro de validação.</returns>
  public static Result<Subscription> Create(
    Guid userId,
    PlanCode planCode,
    SubscriptionStatus status,
    SubscriptionProvider provider,
    ExternalSubscriptionId externalSubscriptionId,
    SubscriptionPeriod period,
    DateTimeOffset utcNow)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<Subscription>(SubscriptionErrors.InvalidUserId);
    }

    if (!Enum.IsDefined(status))
    {
      return Result.Failure<Subscription>(SubscriptionErrors.InvalidStateTransition);
    }

    if (!Enum.IsDefined(provider))
    {
      return Result.Failure<Subscription>(SubscriptionErrors.InvalidProvider);
    }

    var now = utcNow.ToUniversalTime();
    return Result.Success(new Subscription(
      Guid.NewGuid(),
      userId,
      planCode,
      status,
      provider,
      externalSubscriptionId,
      period.CurrentPeriodEndUtc,
      now,
      now));
  }

  /// <summary>
  /// Reidrata uma assinatura previamente persistida no repositório.
  /// </summary>
  public static Subscription Rehydrate(
    Guid id,
    Guid userId,
    PlanCode planCode,
    SubscriptionStatus status,
    SubscriptionProvider provider,
    ExternalSubscriptionId externalSubscriptionId,
    DateTimeOffset currentPeriodEndUtc,
    DateTimeOffset createdAtUtc,
    DateTimeOffset updatedAtUtc) =>
    new(
      id,
      userId,
      planCode,
      status,
      provider,
      externalSubscriptionId,
      currentPeriodEndUtc,
      createdAtUtc,
      updatedAtUtc);

  /// <summary>
  /// Avalia se a assinatura concede acesso aos recursos pagos no instante UTC informado (ADR-0034).
  /// </summary>
  /// <param name="utcNow">Instante de avaliação em UTC.</param>
  /// <returns><c>true</c> quando o entitlement está ativo; caso contrário, <c>false</c>.</returns>
  public bool HasActiveAccessAt(DateTimeOffset utcNow)
  {
    var now = utcNow.ToUniversalTime();
    return Status switch
    {
      // Active, GracePeriod e Canceled concedem acesso apenas enquanto o ciclo pago não tiver vencido.
      SubscriptionStatus.Active or SubscriptionStatus.GracePeriod or SubscriptionStatus.Canceled => CurrentPeriodEndUtc > now,
      SubscriptionStatus.Expired or SubscriptionStatus.Revoked => false,
      _ => false
    };
  }

  /// <summary>
  /// Indica se a assinatura possui cancelamento de renovação agendado para o término do ciclo vigente.
  /// </summary>
  /// <param name="utcNow">Instante de referência em UTC.</param>
  /// <returns><c>true</c> quando o status é <see cref="SubscriptionStatus.Canceled"/> e o ciclo pago ainda está vigente.</returns>
  public bool IsScheduledForCancellationAt(DateTimeOffset utcNow) =>
    Status == SubscriptionStatus.Canceled && CurrentPeriodEndUtc > utcNow.ToUniversalTime();

  /// <summary>
  /// Sincroniza a assinatura com um estado recém-verificado diretamente no provedor (ex.: pós-compra).
  /// </summary>
  public Result SyncFromProvider(
    PlanCode planCode,
    SubscriptionStatus newStatus,
    SubscriptionPeriod period,
    DateTimeOffset utcNow)
  {
    if (!Enum.IsDefined(newStatus))
    {
      return Result.Failure(SubscriptionErrors.InvalidStateTransition);
    }

    PlanCode = planCode;
    Status = newStatus;
    CurrentPeriodEndUtc = period.CurrentPeriodEndUtc;
    UpdatedAtUtc = utcNow.ToUniversalTime();
    return Result.Success();
  }

  /// <summary>
  /// Renova a assinatura para um novo ciclo pago ativo.
  /// </summary>
  public Result Renew(SubscriptionPeriod newPeriod, PlanCode? updatedPlanCode, DateTimeOffset utcNow)
  {
    if (Status == SubscriptionStatus.Revoked)
    {
      return Result.Failure(SubscriptionErrors.InvalidStateTransition);
    }

    if (updatedPlanCode.HasValue)
    {
      PlanCode = updatedPlanCode.Value;
    }

    Status = SubscriptionStatus.Active;
    CurrentPeriodEndUtc = newPeriod.CurrentPeriodEndUtc;
    UpdatedAtUtc = utcNow.ToUniversalTime();
    return Result.Success();
  }

  /// <summary>
  /// Coloca a assinatura em período de carência enquanto o provedor tenta refazer a cobrança.
  /// </summary>
  public Result EnterGracePeriod(SubscriptionPeriod gracePeriod, DateTimeOffset utcNow)
  {
    if (Status is SubscriptionStatus.Revoked or SubscriptionStatus.Expired)
    {
      return Result.Failure(SubscriptionErrors.InvalidStateTransition);
    }

    Status = SubscriptionStatus.GracePeriod;
    CurrentPeriodEndUtc = gracePeriod.CurrentPeriodEndUtc;
    UpdatedAtUtc = utcNow.ToUniversalTime();
    return Result.Success();
  }

  /// <summary>
  /// Registra cancelamento da renovação automática preservando acesso até o fim do ciclo já pago.
  /// </summary>
  public Result Cancel(SubscriptionPeriod currentPeriod, DateTimeOffset utcNow)
  {
    if (Status is SubscriptionStatus.Revoked or SubscriptionStatus.Expired)
    {
      return Result.Failure(SubscriptionErrors.InvalidStateTransition);
    }

    Status = SubscriptionStatus.Canceled;
    CurrentPeriodEndUtc = currentPeriod.CurrentPeriodEndUtc;
    UpdatedAtUtc = utcNow.ToUniversalTime();
    return Result.Success();
  }

  /// <summary>
  /// Marca a assinatura como expirada ao final do ciclo sem renovação.
  /// </summary>
  public Result Expire(DateTimeOffset utcNow)
  {
    if (Status == SubscriptionStatus.Revoked)
    {
      return Result.Failure(SubscriptionErrors.InvalidStateTransition);
    }

    Status = SubscriptionStatus.Expired;
    UpdatedAtUtc = utcNow.ToUniversalTime();
    return Result.Success();
  }

  /// <summary>
  /// Revoga imediatamente a assinatura (ex.: estorno ou reembolso).
  /// </summary>
  public Result Revoke(DateTimeOffset utcNow)
  {
    var now = utcNow.ToUniversalTime();
    Status = SubscriptionStatus.Revoked;
    if (CurrentPeriodEndUtc > now)
    {
      CurrentPeriodEndUtc = now;
    }

    UpdatedAtUtc = now;
    return Result.Success();
  }
}
