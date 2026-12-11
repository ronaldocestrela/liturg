using Liturg.Modules.Account.Application;
using Liturg.Modules.Assistant.Application.Chat;
using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.SharedKernel;

namespace Liturg.Modules.Backoffice.Application.Users;

/// <summary>
/// Caso de uso de visão 360° de um usuário no Backoffice agregando Account, Subscriptions e Assistant sem expor conteúdo de conversas (ADR-0044).
/// </summary>
public sealed class GetAdminUserDetailQuery(
  IAccountAdminService accountAdminService,
  ISubscriptionAdminService subscriptionAdminService,
  IAssistantQuotaOverrideService assistantQuotaService)
{
  /// <summary>
  /// Carrega os metadados operacionais de conta, assinatura e consumo/cotas LLM de um usuário.
  /// </summary>
  public async Task<Result<AdminUser360Detail>> ExecuteAsync(
    Guid userId,
    CancellationToken cancellationToken)
  {
    var accountResult = await accountAdminService.GetUserDetailAsync(userId, cancellationToken);
    if (accountResult.IsFailure)
    {
      return Result.Failure<AdminUser360Detail>(accountResult.Error);
    }

    var subscriptionResult = await subscriptionAdminService.GetUserSubscriptionDetailAsync(
      userId,
      webhookLimit: 20,
      cancellationToken: cancellationToken);
    if (subscriptionResult.IsFailure)
    {
      return Result.Failure<AdminUser360Detail>(subscriptionResult.Error);
    }

    var assistantResult = await assistantQuotaService.GetUserQuotaAndUsageAsync(userId, cancellationToken);
    if (assistantResult.IsFailure)
    {
      return Result.Failure<AdminUser360Detail>(assistantResult.Error);
    }

    return Result.Success(new AdminUser360Detail(
      accountResult.Value,
      subscriptionResult.Value,
      assistantResult.Value));
  }
}
