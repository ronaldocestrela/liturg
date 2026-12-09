using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Subscriptions.Application;

/// <summary>
/// Valida de forma síncrona um recibo de compra junto ao provedor e sincroniza o entitlement no servidor (ADR-0034).
/// </summary>
public sealed class VerifyAndSyncStoreReceiptCommand(
  ISubscriptionRepository repository,
  ISubscriptionReceiptVerifier receiptVerifier,
  TimeProvider timeProvider)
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

    var verifiedResult = await receiptVerifier.VerifyAsync(
      provider,
      tokenResult.Value,
      productId,
      cancellationToken);

    if (verifiedResult.IsFailure)
    {
      return Result.Failure<CurrentSubscriptionDto>(verifiedResult.Error);
    }

    var verified = verifiedResult.Value;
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

    return Result.Success(CurrentSubscriptionDto.FromDomain(subscription, utcNow));
  }
}
