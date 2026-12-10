using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.Modules.Subscriptions.Application.Observability;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;
using Microsoft.Extensions.Logging;

namespace Liturg.Modules.Subscriptions.Application;

/// <summary>
/// Valida de forma síncrona um recibo de compra junto ao provedor e sincroniza o entitlement no servidor (ADR-0034).
/// </summary>
public sealed partial class VerifyAndSyncStoreReceiptCommand(
  ISubscriptionRepository repository,
  IBillingCustomerRepository billingCustomerRepository,
  ISubscriptionReceiptVerifier receiptVerifier,
  TimeProvider timeProvider,
  SubscriptionsTelemetry? telemetry = null,
  ILogger<VerifyAndSyncStoreReceiptCommand>? logger = null)
{
  /// <summary>
  /// Executa a verificação do recibo e cria ou atualiza a assinatura do usuário.
  /// </summary>
  /// <param name="userId">Identificador da conta LITURG autenticada.</param>
  /// <param name="provider">Provedor onde a compra foi realizada.</param>
  /// <param name="rawReceiptToken">Recibo, token de compra ou ID de sessão de checkout.</param>
  /// <param name="productId">Identificador opcional do produto/plano na loja.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com o estado sincronizado da assinatura.</returns>
  public async Task<Result<CurrentSubscriptionDto>> ExecuteAsync(
    Guid userId,
    SubscriptionProvider provider,
    string? rawReceiptToken,
    string? productId = null,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<CurrentSubscriptionDto>(SubscriptionErrors.InvalidUserId);
    }

    if (!Enum.IsDefined(provider) || provider == SubscriptionProvider.Manual)
    {
      return Result.Failure<CurrentSubscriptionDto>(SubscriptionErrors.InvalidProvider);
    }

    var tokenResult = ReceiptToken.Create(rawReceiptToken);
    if (tokenResult.IsFailure)
    {
      return Result.Failure<CurrentSubscriptionDto>(tokenResult.Error);
    }

    var providerTag = provider.ToString().ToLowerInvariant();
    var verifiedResult = await receiptVerifier.VerifyAsync(
      provider,
      tokenResult.Value,
      productId,
      cancellationToken);

    if (verifiedResult.IsFailure)
    {
      var failureOutcome = string.Equals(
          verifiedResult.Error.Code,
          SubscriptionErrors.CheckoutPaymentNotCompleted.Code,
          StringComparison.Ordinal)
        ? "payment_not_completed"
        : verifiedResult.Error.ErrorType == ErrorType.ExternalFailure
          ? "provider_error"
          : "validation_error";

      telemetry?.RecordCheckoutVerified(providerTag, failureOutcome);
      return Result.Failure<CurrentSubscriptionDto>(verifiedResult.Error);
    }

    var verified = verifiedResult.Value;

    // Hardening de titularidade: impede que uma sessão/recibo pertencente a outra conta seja reivindicado.
    if (verified.ExpectedUserId.HasValue && verified.ExpectedUserId.Value != userId)
    {
      telemetry?.RecordCheckoutVerified(providerTag, "ownership_mismatch");
      if (logger is not null)
      {
        LogReceiptOwnershipMismatch(logger, providerTag, userId);
      }

      return Result.Failure<CurrentSubscriptionDto>(SubscriptionErrors.ReceiptOwnershipMismatch);
    }

    BillingCustomer? existingUserCustomer = null;
    if (verified.ExternalCustomerId.HasValue)
    {
      var linkedByExternal = await billingCustomerRepository.GetByExternalCustomerIdAsync(
        verified.Provider,
        verified.ExternalCustomerId.Value,
        cancellationToken);

      if (linkedByExternal is not null && linkedByExternal.UserId != userId)
      {
        telemetry?.RecordCheckoutVerified(providerTag, "ownership_mismatch");
        if (logger is not null)
        {
          LogReceiptOwnershipMismatch(logger, providerTag, userId);
        }

        return Result.Failure<CurrentSubscriptionDto>(SubscriptionErrors.ReceiptOwnershipMismatch);
      }

      existingUserCustomer = await billingCustomerRepository.GetByUserAsync(
        userId,
        verified.Provider,
        cancellationToken);

      if (existingUserCustomer is not null
          && existingUserCustomer.ExternalCustomerId != verified.ExternalCustomerId.Value
          && verified.ExpectedUserId != userId)
      {
        telemetry?.RecordCheckoutVerified(providerTag, "ownership_mismatch");
        if (logger is not null)
        {
          LogReceiptOwnershipMismatch(logger, providerTag, userId);
        }

        return Result.Failure<CurrentSubscriptionDto>(SubscriptionErrors.ReceiptOwnershipMismatch);
      }
    }

    var periodResult = SubscriptionPeriod.Create(verified.CurrentPeriodEndUtc);
    if (periodResult.IsFailure)
    {
      return Result.Failure<CurrentSubscriptionDto>(periodResult.Error);
    }

    var utcNow = timeProvider.GetUtcNow();
    var existing = await repository.GetByExternalIdAsync(
      verified.Provider,
      verified.ExternalSubscriptionId,
      cancellationToken);

    Subscription subscription;
    if (existing is not null)
    {
      // Impede que outra conta sequestre um recibo/assinatura já vinculada a um usuário diferente.
      if (existing.UserId != userId)
      {
        telemetry?.RecordCheckoutVerified(providerTag, "ownership_mismatch");
        if (logger is not null)
        {
          LogReceiptOwnershipMismatch(logger, providerTag, userId);
        }

        return Result.Failure<CurrentSubscriptionDto>(SubscriptionErrors.ReceiptAlreadyLinkedToAnotherUser);
      }

      var syncResult = existing.SyncFromProvider(
        verified.PlanCode,
        verified.Status,
        periodResult.Value,
        utcNow);

      if (syncResult.IsFailure)
      {
        return Result.Failure<CurrentSubscriptionDto>(syncResult.Error);
      }

      subscription = existing;
    }
    else
    {
      var createResult = Subscription.Create(
        userId,
        verified.PlanCode,
        verified.Status,
        verified.Provider,
        verified.ExternalSubscriptionId,
        periodResult.Value,
        utcNow);

      if (createResult.IsFailure)
      {
        return Result.Failure<CurrentSubscriptionDto>(createResult.Error);
      }

      subscription = createResult.Value;
    }

    var persistResult = await repository.UpsertAsync(subscription, cancellationToken);
    if (persistResult.IsFailure)
    {
      return Result.Failure<CurrentSubscriptionDto>(persistResult.Error);
    }

    if (verified.ExternalCustomerId.HasValue)
    {
      if (existingUserCustomer is null)
      {
        var customerResult = BillingCustomer.Create(
          userId,
          verified.Provider,
          verified.ExternalCustomerId.Value,
          utcNow);

        if (customerResult.IsFailure)
        {
          return Result.Failure<CurrentSubscriptionDto>(customerResult.Error);
        }

        var upsertCustomerResult = await billingCustomerRepository.UpsertAsync(
          customerResult.Value,
          cancellationToken);

        if (upsertCustomerResult.IsFailure)
        {
          return Result.Failure<CurrentSubscriptionDto>(upsertCustomerResult.Error);
        }
      }
      else if (existingUserCustomer.ExternalCustomerId != verified.ExternalCustomerId.Value)
      {
        existingUserCustomer.UpdateExternalCustomerId(verified.ExternalCustomerId.Value, utcNow);
        var upsertCustomerResult = await billingCustomerRepository.UpsertAsync(
          existingUserCustomer,
          cancellationToken);

        if (upsertCustomerResult.IsFailure)
        {
          return Result.Failure<CurrentSubscriptionDto>(upsertCustomerResult.Error);
        }
      }
    }

    telemetry?.RecordCheckoutVerified(providerTag, "success");
    if (logger is not null)
    {
      LogReceiptVerified(logger, providerTag, userId, subscription.PlanCode.Value, subscription.Status);
    }

    return Result.Success(CurrentSubscriptionDto.FromDomain(subscription, utcNow));
  }

  [LoggerMessage(
    Level = LogLevel.Warning,
    Message = "Tentativa de verificação de recibo/checkout com divergência de titularidade (provedor {Provider}, usuário {UserId}).")]
  private static partial void LogReceiptOwnershipMismatch(
    ILogger logger,
    string provider,
    Guid userId);

  [LoggerMessage(
    Level = LogLevel.Information,
    Message = "Recibo/checkout verificado e sincronizado (provedor {Provider}, usuário {UserId}, plano {PlanCode}, status {Status}).")]
  private static partial void LogReceiptVerified(
    ILogger logger,
    string provider,
    Guid userId,
    string planCode,
    SubscriptionStatus status);
}
