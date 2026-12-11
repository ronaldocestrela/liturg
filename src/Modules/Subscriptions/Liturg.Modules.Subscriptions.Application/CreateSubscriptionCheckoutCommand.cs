using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.Modules.Subscriptions.Application.Observability;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;
using Microsoft.Extensions.Logging;

namespace Liturg.Modules.Subscriptions.Application;

/// <summary>
/// Orquestra a criação autenticada de uma sessão de checkout recorrente na Stripe (ADR-0049 / ADR-0050).
/// </summary>
public sealed partial class CreateSubscriptionCheckoutCommand(
  ISubscriptionRepository subscriptionRepository,
  IBillingCustomerRepository billingCustomerRepository,
  IPaymentPlanCatalog planCatalog,
  IPaymentCheckoutGateway checkoutGateway,
  TimeProvider timeProvider,
  SubscriptionsTelemetry? telemetry = null,
  ILogger<CreateSubscriptionCheckoutCommand>? logger = null)
{
  /// <summary>
  /// Rota de retorno padrão aplicada quando o cliente omite <c>returnPath</c>.
  /// </summary>
  public const string DefaultReturnPath = "/assistente";

  /// <summary>
  /// Janela de idempotência em segundos utilizada para evitar sessões duplicadas em cliques repetidos.
  /// </summary>
  public const long IdempotencyWindowSeconds = 120;

  private static readonly HashSet<string> AllowedReturnPaths = new(StringComparer.OrdinalIgnoreCase)
  {
    "/assistente",
    "/conta"
  };

  /// <summary>
  /// Valida elegibilidade, impede checkout duplicado, cria/reutiliza o cliente de cobrança e inicia a sessão de checkout.
  /// </summary>
  /// <param name="userId">Identificador da conta LITURG autenticada.</param>
  /// <param name="customerEmail">E-mail da conta LITURG obtido do token autenticado, quando disponível.</param>
  /// <param name="rawPlanCode">Código interno do plano selecionado (ex.: <c>liturg_mensal</c>).</param>
  /// <param name="rawReturnPath">Rota relativa interna de retorno pós-checkout (padrão <c>/assistente</c>).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com os dados da sessão criada ou erro previsível.</returns>
  public async Task<Result<CheckoutSessionDto>> ExecuteAsync(
    Guid userId,
    string? customerEmail,
    string? rawPlanCode,
    string? rawReturnPath = null,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<CheckoutSessionDto>(SubscriptionErrors.InvalidUserId);
    }

    var returnPathResult = ValidateReturnPath(rawReturnPath);
    if (returnPathResult.IsFailure)
    {
      return Result.Failure<CheckoutSessionDto>(returnPathResult.Error);
    }

    var planCodeResult = PlanCode.Create(rawPlanCode);
    if (planCodeResult.IsFailure)
    {
      return Result.Failure<CheckoutSessionDto>(planCodeResult.Error);
    }

    var utcNow = timeProvider.GetUtcNow();
    var existingSubscription = await subscriptionRepository.GetLatestByUserIdAsync(userId, cancellationToken);
    if (existingSubscription is not null
        && existingSubscription.Status is SubscriptionStatus.Active or SubscriptionStatus.GracePeriod
        && existingSubscription.HasActiveAccessAt(utcNow))
    {
      // Assinante vigente deve gerenciar ou alterar o plano pelo Customer Portal para evitar cobrança em duplicidade.
      return Result.Failure<CheckoutSessionDto>(SubscriptionErrors.ActiveSubscriptionAlreadyExists);
    }

    var resolvedPlanResult = planCatalog.ResolvePlan(SubscriptionProvider.Stripe, planCodeResult.Value);
    if (resolvedPlanResult.IsFailure)
    {
      return Result.Failure<CheckoutSessionDto>(resolvedPlanResult.Error);
    }

    var resolvedPlan = resolvedPlanResult.Value;
    // Evita múltiplos períodos gratuitos para uma mesma conta LITURG que já possui histórico de assinatura.
    var eligibleTrialDays = existingSubscription is null ? resolvedPlan.Option.TrialDays : 0;

    var existingCustomer = await billingCustomerRepository.GetByUserAsync(
      userId,
      SubscriptionProvider.Stripe,
      cancellationToken);

    var windowBucket = utcNow.ToUnixTimeSeconds() / IdempotencyWindowSeconds;
    var idempotencyKey =
      $"checkout:{userId:N}:{resolvedPlan.Option.PlanCode.Value.ToLowerInvariant()}:{returnPathResult.Value}:{windowBucket}";

    var gatewayRequest = new CreateSubscriptionCheckoutRequest(
      SubscriptionProvider.Stripe,
      userId,
      string.IsNullOrWhiteSpace(customerEmail) ? null : customerEmail.Trim(),
      existingCustomer?.ExternalCustomerId,
      resolvedPlan.Option.PlanCode,
      resolvedPlan.ProviderPriceId,
      eligibleTrialDays,
      returnPathResult.Value,
      idempotencyKey);

    var sessionResult = await checkoutGateway.CreateSubscriptionCheckoutAsync(gatewayRequest, cancellationToken);
    if (sessionResult.IsFailure)
    {
      return Result.Failure<CheckoutSessionDto>(sessionResult.Error);
    }

    var session = sessionResult.Value;
    var customerPersistResult = await EnsureBillingCustomerPersistedAsync(
      userId,
      existingCustomer,
      session.ExternalCustomerId,
      utcNow,
      cancellationToken);

    if (customerPersistResult.IsFailure)
    {
      return Result.Failure<CheckoutSessionDto>(customerPersistResult.Error);
    }

    telemetry?.RecordCheckoutCreated("stripe", resolvedPlan.Option.PlanCode.Value);
    if (logger is not null)
    {
      LogCheckoutSessionCreated(logger, userId, resolvedPlan.Option.PlanCode.Value, session.SessionId);
    }

    return Result.Success(new CheckoutSessionDto(
      session.CheckoutUrl.Value,
      session.SessionId,
      "stripe"));
  }

  private async Task<Result> EnsureBillingCustomerPersistedAsync(
    Guid userId,
    BillingCustomer? existingCustomer,
    ExternalCustomerId externalCustomerId,
    DateTimeOffset utcNow,
    CancellationToken cancellationToken)
  {
    if (existingCustomer is not null)
    {
      if (existingCustomer.ExternalCustomerId == externalCustomerId)
      {
        return Result.Success();
      }

      existingCustomer.UpdateExternalCustomerId(externalCustomerId, utcNow);
      return await billingCustomerRepository.UpsertAsync(existingCustomer, cancellationToken);
    }

    var createResult = BillingCustomer.Create(
      userId,
      SubscriptionProvider.Stripe,
      externalCustomerId,
      utcNow);

    if (createResult.IsFailure)
    {
      return Result.Failure(createResult.Error);
    }

    return await billingCustomerRepository.UpsertAsync(createResult.Value, cancellationToken);
  }

  private static Result<string> ValidateReturnPath(string? rawReturnPath)
  {
    if (string.IsNullOrWhiteSpace(rawReturnPath))
    {
      return Result.Success(DefaultReturnPath);
    }

    var trimmed = rawReturnPath.Trim();
    if (trimmed.Length > 1 && trimmed.EndsWith('/'))
    {
      trimmed = trimmed.TrimEnd('/');
    }

    if (!AllowedReturnPaths.Contains(trimmed))
    {
      return Result.Failure<string>(SubscriptionErrors.InvalidReturnPath);
    }

    return Result.Success(trimmed.ToLowerInvariant());
  }

  [LoggerMessage(
    Level = LogLevel.Information,
    Message = "Sessão de checkout Stripe criada com sucesso (usuário {UserId}, plano {PlanCode}, sessão {SessionId}).")]
  private static partial void LogCheckoutSessionCreated(
    ILogger logger,
    Guid userId,
    string planCode,
    string sessionId);
}
