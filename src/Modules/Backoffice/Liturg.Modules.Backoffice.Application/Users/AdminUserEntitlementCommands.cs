using System.Text.Json;
using Liturg.Modules.Account.Application;
using Liturg.Modules.Assistant.Application.Chat;
using Liturg.Modules.Backoffice.Domain;
using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.SharedKernel;

namespace Liturg.Modules.Backoffice.Application.Users;

/// <summary>
/// Caso de uso auditado para conceder, ajustar ou revogar manualmente a assinatura de um usuário (restrito a <c>Admin</c>, ADR-0044).
/// </summary>
public sealed class OverrideAdminUserSubscriptionCommand(
  IAccountAdminService accountAdminService,
  ISubscriptionAdminService subscriptionAdminService,
  AuditedAdminActionExecutor auditExecutor)
{
  /// <summary>
  /// Valida existência da conta, aplica o override manual em Subscriptions e grava auditoria obrigatória.
  /// </summary>
  public async Task<Result<SubscriptionAdminSummary>> ExecuteAsync(
    Guid actorUserId,
    string actorEmail,
    Guid targetUserId,
    ManualSubscriptionOverrideRequest request,
    string? reason,
    string? ipAddress,
    CancellationToken cancellationToken)
  {
    ArgumentNullException.ThrowIfNull(request);

    var metadata = JsonSerializer.Serialize(new
    {
      status = request.Status,
      planCode = request.PlanCode,
      currentPeriodEndUtc = request.CurrentPeriodEndUtc
    });

    var auditContext = new AdminAuditContext(
      actorUserId,
      actorEmail,
      "user.subscription.override",
      "Subscription",
      targetUserId.ToString(),
      reason ?? string.Empty,
      MetadataJson: metadata,
      IpAddress: ipAddress);

    return await auditExecutor.ExecuteAsync(
      auditContext,
      async ct =>
      {
        var userExists = await accountAdminService.GetUserDetailAsync(targetUserId, ct);
        if (userExists.IsFailure)
        {
          return Result.Failure<SubscriptionAdminSummary>(userExists.Error);
        }

        return await subscriptionAdminService.ApplyManualOverrideAsync(targetUserId, request, ct);
      },
      cancellationToken);
  }
}

/// <summary>
/// Caso de uso auditado para reconciliar o estado da assinatura de um usuário diretamente junto ao gateway externo (ex.: Stripe),
/// acessível aos papéis <c>Support</c> e <c>Admin</c> (ADR-0042 / ADR-0051).
/// </summary>
public sealed class ReconcileAdminUserSubscriptionCommand(
  IAccountAdminService accountAdminService,
  ISubscriptionAdminService subscriptionAdminService,
  AuditedAdminActionExecutor auditExecutor)
{
  /// <summary>
  /// Valida existência da conta, consulta o estado autoritativo no gateway de pagamento e grava auditoria obrigatória.
  /// </summary>
  public async Task<Result<SubscriptionAdminSummary>> ExecuteAsync(
    Guid actorUserId,
    string actorEmail,
    Guid targetUserId,
    string? reason,
    string? ipAddress,
    CancellationToken cancellationToken)
  {
    var auditContext = new AdminAuditContext(
      actorUserId,
      actorEmail,
      "user.subscription.reconcile",
      "Subscription",
      targetUserId.ToString(),
      reason ?? string.Empty,
      MetadataJson: null,
      IpAddress: ipAddress);

    return await auditExecutor.ExecuteAsync(
      auditContext,
      async ct =>
      {
        var userExists = await accountAdminService.GetUserDetailAsync(targetUserId, ct);
        if (userExists.IsFailure)
        {
          return Result.Failure<SubscriptionAdminSummary>(userExists.Error);
        }

        return await subscriptionAdminService.ReconcileSubscriptionAsync(targetUserId, ct);
      },
      cancellationToken);
  }
}

/// <summary>
/// Caso de uso auditado para definir ou remover o override temporário de cota diária/mensal de LLM de um usuário (ADR-0044).
/// </summary>
public sealed class SetAdminUserLlmQuotaCommand(
  IAccountAdminService accountAdminService,
  IAssistantQuotaOverrideService assistantQuotaService,
  AuditedAdminActionExecutor auditExecutor)
{
  /// <summary>
  /// Valida existência da conta, aplica/remove o override de cota em Assistant e grava auditoria obrigatória.
  /// </summary>
  public async Task<Result<AssistantUserQuotaStatusDto>> ExecuteAsync(
    Guid actorUserId,
    string actorEmail,
    Guid targetUserId,
    int? dailyMessageQuota,
    long? monthlyTokenQuota,
    DateTimeOffset? expiresAtUtc,
    string? reason,
    string? ipAddress,
    CancellationToken cancellationToken)
  {
    var metadata = JsonSerializer.Serialize(new
    {
      dailyMessageQuota,
      monthlyTokenQuota,
      expiresAtUtc
    });

    var auditContext = new AdminAuditContext(
      actorUserId,
      actorEmail,
      "user.llm_quota.override",
      "LlmQuota",
      targetUserId.ToString(),
      reason ?? string.Empty,
      MetadataJson: metadata,
      IpAddress: ipAddress);

    return await auditExecutor.ExecuteAsync(
      auditContext,
      async ct =>
      {
        var userExists = await accountAdminService.GetUserDetailAsync(targetUserId, ct);
        if (userExists.IsFailure)
        {
          return Result.Failure<AssistantUserQuotaStatusDto>(userExists.Error);
        }

        return await assistantQuotaService.SetQuotaOverrideAsync(
          targetUserId,
          new SetAssistantQuotaOverrideRequest(
            dailyMessageQuota,
            monthlyTokenQuota,
            expiresAtUtc,
            reason ?? string.Empty,
            actorUserId),
          ct);
      },
      cancellationToken);
  }
}
