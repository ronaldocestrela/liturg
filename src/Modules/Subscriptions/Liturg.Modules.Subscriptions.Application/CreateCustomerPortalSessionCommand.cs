using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.Modules.Subscriptions.Application.Observability;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;
using Microsoft.Extensions.Logging;

namespace Liturg.Modules.Subscriptions.Application;

/// <summary>
/// Orquestra a criação autenticada de uma sessão no Portal do Assinante (Stripe Customer Portal, ADR-0049 / ADR-0050).
/// </summary>
public sealed partial class CreateCustomerPortalSessionCommand(
  ISubscriptionRepository subscriptionRepository,
  IBillingCustomerRepository billingCustomerRepository,
  IPaymentCustomerPortalGateway portalGateway,
  TimeProvider timeProvider,
  SubscriptionsTelemetry? telemetry = null,
  ILogger<CreateCustomerPortalSessionCommand>? logger = null)
{
  /// <summary>
  /// Rota de retorno padrão aplicada quando o cliente omite <c>returnPath</c>.
  /// </summary>
  public const string DefaultReturnPath = "/conta";

  /// <summary>
  /// Janela de idempotência em segundos utilizada para evitar sessões duplicadas em cliques repetidos.
  /// </summary>
  public const long IdempotencyWindowSeconds = 60;

  private static readonly HashSet<string> AllowedReturnPaths = new(StringComparer.OrdinalIgnoreCase)
  {
    "/conta",
    "/assistente"
  };

  /// <summary>
  /// Valida a rota de retorno, verifica o vínculo de cliente de cobrança Stripe do usuário autenticado
  /// e solicita a criação da sessão temporária no portal de autogestão.
  /// </summary>
  /// <param name="userId">Identificador da conta LITURG autenticada.</param>
  /// <param name="rawReturnPath">Rota relativa interna para retorno ao sair do portal (padrão <c>/conta</c>).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com a URL do portal ou erro previsível.</returns>
  public async Task<Result<CustomerPortalSessionDto>> ExecuteAsync(
    Guid userId,
    string? rawReturnPath = null,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<CustomerPortalSessionDto>(SubscriptionErrors.InvalidUserId);
    }

    var returnPathResult = ValidateReturnPath(rawReturnPath);
    if (returnPathResult.IsFailure)
    {
      return Result.Failure<CustomerPortalSessionDto>(returnPathResult.Error);
    }

    var utcNow = timeProvider.GetUtcNow();
    var latestSubscription = await subscriptionRepository.GetLatestByUserIdAsync(userId, cancellationToken);
    if (latestSubscription is not null
        && latestSubscription.Provider != SubscriptionProvider.Stripe
        && latestSubscription.HasActiveAccessAt(utcNow))
    {
      // Assinaturas vigentes concedidas por cortesia manual ou lojas mobile não são geridas pelo portal Web da Stripe.
      return Result.Failure<CustomerPortalSessionDto>(SubscriptionErrors.PortalNotAvailableForProvider);
    }

    var billingCustomer = await billingCustomerRepository.GetByUserAsync(
      userId,
      SubscriptionProvider.Stripe,
      cancellationToken);

    if (billingCustomer is null)
    {
      if (latestSubscription is not null && latestSubscription.Provider != SubscriptionProvider.Stripe)
      {
        return Result.Failure<CustomerPortalSessionDto>(SubscriptionErrors.PortalNotAvailableForProvider);
      }

      return Result.Failure<CustomerPortalSessionDto>(SubscriptionErrors.BillingCustomerNotFound);
    }

    var windowBucket = utcNow.ToUnixTimeSeconds() / IdempotencyWindowSeconds;
    var idempotencyKey = $"portal:{userId:N}:{returnPathResult.Value}:{windowBucket}";

    var gatewayRequest = new CreateCustomerPortalSessionRequest(
      SubscriptionProvider.Stripe,
      billingCustomer.ExternalCustomerId,
      returnPathResult.Value,
      idempotencyKey);

    var portalResult = await portalGateway.CreatePortalSessionAsync(gatewayRequest, cancellationToken);
    if (portalResult.IsFailure)
    {
      return Result.Failure<CustomerPortalSessionDto>(portalResult.Error);
    }

    telemetry?.RecordPortalCreated("stripe");
    if (logger is not null)
    {
      LogPortalSessionCreated(logger, userId, returnPathResult.Value);
    }

    return Result.Success(new CustomerPortalSessionDto(portalResult.Value.PortalUrl.Value));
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
    Message = "Sessão do Portal do Assinante Stripe criada com sucesso (usuário {UserId}, retorno {ReturnPath}).")]
  private static partial void LogPortalSessionCreated(
    ILogger logger,
    Guid userId,
    string returnPath);
}
