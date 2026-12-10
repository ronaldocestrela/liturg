using Liturg.Modules.Account.Application;
using Liturg.Modules.Assistant.Application.Chat;
using Liturg.Modules.Backoffice.Application;
using Liturg.Modules.Backoffice.Application.Audit;
using Liturg.Modules.Backoffice.Application.Users;
using Liturg.Modules.Subscriptions.Application.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace Liturg.Modules.Backoffice.Api;

/// <summary>
/// Registro de endpoints Minimal API da Fase 3 do Backoffice: gestão de usuários, assinaturas, cotas LLM e auditoria (ADR-0042 e ADR-0044).
/// </summary>
internal static class BackofficeUserEndpoints
{
  /// <summary>
  /// Mapeia os grupos <c>/users</c> e <c>/audit-logs</c> sob o grupo raiz <c>/api/v1/admin</c>.
  /// </summary>
  public static void MapUserAndAuditEndpoints(RouteGroupBuilder admin)
  {
    var usersRead = admin
      .MapGroup("/users")
      .WithTags("Backoffice Users")
      .RequireAuthorization(BackofficeAuthConstants.PolicyRead)
      .RequireRateLimiting(BackofficeAuthConstants.RateLimitPolicyName)
      .AddEndpointFilter(BackofficeEndpointFilters.EnforceActiveOperatorAsync);

    usersRead.MapGet(
        "/",
        async (
          [FromQuery] string? search,
          [FromQuery] string? status,
          [FromQuery] string? role,
          [FromQuery] string? subscriptionStatus,
          [FromQuery] string? provider,
          [FromQuery] DateTimeOffset? createdFromUtc,
          [FromQuery] DateTimeOffset? createdToUtc,
          [FromQuery] int? page,
          [FromQuery] int? pageSize,
          ListAdminUsersQuery query,
          CancellationToken ct) =>
        {
          var filter = new ListAdminUsersFilter(
            search,
            status,
            role,
            subscriptionStatus,
            provider,
            createdFromUtc,
            createdToUtc,
            page ?? 1,
            pageSize ?? 20);

          var result = await query.ExecuteAsync(filter, ct);
          return result.IsSuccess ? Results.Ok(ToContract(result.Value)) : BackofficeEndpoints.ToProblem(result.Error);
        })
      .WithName("BackofficeListUsers")
      .WithSummary("Lista usuários de forma paginada e filtrada para o Backoffice")
      .WithDescription("Permite busca por e-mail/nome e filtros combinados por status da conta, papel, status/provedor de assinatura e período de cadastro.")
      .Produces<AdminUserListPageContract>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    usersRead.MapGet(
        "/{id:guid}",
        async (
          Guid id,
          GetAdminUserDetailQuery query,
          CancellationToken ct) =>
        {
          var result = await query.ExecuteAsync(id, ct);
          return result.IsSuccess ? Results.Ok(ToContract(result.Value)) : BackofficeEndpoints.ToProblem(result.Error);
        })
      .WithName("BackofficeGetUserDetail")
      .WithSummary("Obtém visão 360° operacional de um usuário sem conteúdo de conversas")
      .WithDescription("Retorna conta, provedores sociais vinculados, assinatura atual, webhooks recentes, contagens devocionais, consumo LLM e status de cotas.")
      .Produces<AdminUser360Contract>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    var usersSupport = admin
      .MapGroup("/users")
      .WithTags("Backoffice Users")
      .RequireAuthorization(BackofficeAuthConstants.PolicySupport)
      .RequireRateLimiting(BackofficeAuthConstants.RateLimitPolicyName)
      .AddEndpointFilter(BackofficeEndpointFilters.EnforceActiveOperatorAsync);

    usersSupport.MapPost(
        "/{id:guid}/suspend",
        async (
          Guid id,
          AdminActionReasonRequest body,
          HttpContext httpContext,
          SuspendAdminUserCommand command,
          CancellationToken ct) =>
        {
          var actorId = BackofficeEndpointFilters.TryGetUserId(httpContext.User)!.Value;
          var actorEmail = BackofficeEndpointFilters.GetEmail(httpContext.User);
          var ip = httpContext.Connection.RemoteIpAddress?.ToString();

          var result = await command.ExecuteAsync(actorId, actorEmail, id, body.Reason, ip, ct);
          return result.IsSuccess ? Results.Ok(ToContract(result.Value)) : BackofficeEndpoints.ToProblem(result.Error);
        })
      .WithName("BackofficeSuspendUser")
      .WithSummary("Suspende uma conta de usuário e revoga suas sessões ativas")
      .WithDescription("Exige motivo obrigatório, grava auditoria em AdminAuditLogs, bloqueia imediatamente novos acessos e revoga refresh tokens.")
      .Produces<AdminUserLifecycleContract>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    usersSupport.MapPost(
        "/{id:guid}/reactivate",
        async (
          Guid id,
          AdminActionReasonRequest body,
          HttpContext httpContext,
          ReactivateAdminUserCommand command,
          CancellationToken ct) =>
        {
          var actorId = BackofficeEndpointFilters.TryGetUserId(httpContext.User)!.Value;
          var actorEmail = BackofficeEndpointFilters.GetEmail(httpContext.User);
          var ip = httpContext.Connection.RemoteIpAddress?.ToString();

          var result = await command.ExecuteAsync(actorId, actorEmail, id, body.Reason, ip, ct);
          return result.IsSuccess ? Results.Ok(ToContract(result.Value)) : BackofficeEndpoints.ToProblem(result.Error);
        })
      .WithName("BackofficeReactivateUser")
      .WithSummary("Reativa uma conta previamente suspensa")
      .WithDescription("Restaura o status Active da conta alvo com motivo obrigatório registrado na trilha de auditoria.")
      .Produces<AdminUserLifecycleContract>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    usersSupport.MapPost(
        "/{id:guid}/sessions/revoke",
        async (
          Guid id,
          AdminActionReasonRequest body,
          HttpContext httpContext,
          RevokeAdminUserSessionsCommand command,
          CancellationToken ct) =>
        {
          var actorId = BackofficeEndpointFilters.TryGetUserId(httpContext.User)!.Value;
          var actorEmail = BackofficeEndpointFilters.GetEmail(httpContext.User);
          var ip = httpContext.Connection.RemoteIpAddress?.ToString();

          var result = await command.ExecuteAsync(actorId, actorEmail, id, body.Reason, ip, ct);
          return result.IsSuccess ? Results.Ok(ToContract(result.Value)) : BackofficeEndpoints.ToProblem(result.Error);
        })
      .WithName("BackofficeRevokeUserSessions")
      .WithSummary("Força logout global revogando todos os refresh tokens do usuário")
      .WithDescription("Revoga todos os refresh tokens do aplicativo público e do Backoffice da conta alvo com auditoria obrigatória.")
      .Produces<AdminUserSessionsRevokedContract>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    usersSupport.MapPut(
        "/{id:guid}/llm-quota",
        async (
          Guid id,
          AdminLlmQuotaOverrideRequest body,
          HttpContext httpContext,
          SetAdminUserLlmQuotaCommand command,
          CancellationToken ct) =>
        {
          var actorId = BackofficeEndpointFilters.TryGetUserId(httpContext.User)!.Value;
          var actorEmail = BackofficeEndpointFilters.GetEmail(httpContext.User);
          var ip = httpContext.Connection.RemoteIpAddress?.ToString();

          var result = await command.ExecuteAsync(
            actorId,
            actorEmail,
            id,
            body.DailyMessageQuota,
            body.MonthlyTokenQuota,
            body.ExpiresAtUtc,
            body.Reason,
            ip,
            ct);
          return result.IsSuccess ? Results.Ok(ToContract(result.Value)) : BackofficeEndpoints.ToProblem(result.Error);
        })
      .WithName("BackofficeSetUserLlmQuota")
      .WithSummary("Define ou remove override temporário de cota diária/mensal de LLM")
      .WithDescription("Sobrescreve as cotas padrão de perguntas/dia e tokens/mês do Assistente para o usuário alvo (enviar ambos nulos restaura o padrão).")
      .Produces<AdminUserAssistantQuotaContract>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    usersSupport.MapPost(
        "/{id:guid}/subscription/reconcile",
        async (
          Guid id,
          AdminActionReasonRequest body,
          HttpContext httpContext,
          ReconcileAdminUserSubscriptionCommand command,
          CancellationToken ct) =>
        {
          var actorId = BackofficeEndpointFilters.TryGetUserId(httpContext.User)!.Value;
          var actorEmail = BackofficeEndpointFilters.GetEmail(httpContext.User);
          var ip = httpContext.Connection.RemoteIpAddress?.ToString();

          var result = await command.ExecuteAsync(actorId, actorEmail, id, body.Reason, ip, ct);
          return result.IsSuccess ? Results.Ok(ToContract(result.Value)) : BackofficeEndpoints.ToProblem(result.Error);
        })
      .WithName("BackofficeReconcileUserSubscription")
      .WithSummary("Reconcilia a assinatura do usuário diretamente com a API do gateway (Stripe)")
      .WithDescription("Ação auditada (Support/Admin) com motivo obrigatório em AdminAuditLogs para sincronizar o status da assinatura diretamente na Stripe.")
      .Produces<AdminSubscriptionSummaryContract>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
      .ProducesProblem(StatusCodes.Status429TooManyRequests)
      .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    var usersAdmin = admin
      .MapGroup("/users")
      .WithTags("Backoffice Users")
      .RequireAuthorization(BackofficeAuthConstants.PolicyAdmin)
      .RequireRateLimiting(BackofficeAuthConstants.RateLimitPolicyName)
      .AddEndpointFilter(BackofficeEndpointFilters.EnforceActiveOperatorAsync);

    usersAdmin.MapPost(
        "/{id:guid}/subscription/override",
        async (
          Guid id,
          AdminSubscriptionOverrideRequest body,
          HttpContext httpContext,
          OverrideAdminUserSubscriptionCommand command,
          CancellationToken ct) =>
        {
          var actorId = BackofficeEndpointFilters.TryGetUserId(httpContext.User)!.Value;
          var actorEmail = BackofficeEndpointFilters.GetEmail(httpContext.User);
          var ip = httpContext.Connection.RemoteIpAddress?.ToString();

          var request = new ManualSubscriptionOverrideRequest(
            body.Status,
            body.PlanCode,
            body.CurrentPeriodEndUtc);

          var result = await command.ExecuteAsync(actorId, actorEmail, id, request, body.Reason, ip, ct);
          return result.IsSuccess ? Results.Ok(ToContract(result.Value)) : BackofficeEndpoints.ToProblem(result.Error);
        })
      .WithName("BackofficeOverrideUserSubscription")
      .WithSummary("Concede, ajusta ou revoga manualmente a assinatura de um usuário")
      .WithDescription("Ação restrita a Admin com auditoria obrigatória para concessão de cortesia/suporte (provedor Manual) ou revogação imediata.")
      .Produces<AdminSubscriptionSummaryContract>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    usersAdmin.MapPut(
        "/{id:guid}/role",
        async (
          Guid id,
          AdminChangeRoleRequest body,
          HttpContext httpContext,
          ChangeAdminUserRoleCommand command,
          CancellationToken ct) =>
        {
          var actorId = BackofficeEndpointFilters.TryGetUserId(httpContext.User)!.Value;
          var actorEmail = BackofficeEndpointFilters.GetEmail(httpContext.User);
          var ip = httpContext.Connection.RemoteIpAddress?.ToString();

          var result = await command.ExecuteAsync(actorId, actorEmail, id, body.Role, body.Reason, ip, ct);
          return result.IsSuccess ? Results.Ok(ToContract(result.Value)) : BackofficeEndpoints.ToProblem(result.Error);
        })
      .WithName("BackofficeChangeUserRole")
      .WithSummary("Altera o papel operacional de uma conta (User, Analyst, Support, Admin)")
      .WithDescription("Ação restrita a Admin com auditoria obrigatória; impede auto-alteração e protege o último administrador ativo.")
      .Produces<AdminUserRoleChangedContract>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    var auditRead = admin
      .MapGroup("/audit-logs")
      .WithTags("Backoffice Audit")
      .RequireAuthorization(BackofficeAuthConstants.PolicyRead)
      .RequireRateLimiting(BackofficeAuthConstants.RateLimitPolicyName)
      .AddEndpointFilter(BackofficeEndpointFilters.EnforceActiveOperatorAsync);

    auditRead.MapGet(
        "/",
        async (
          [FromQuery] Guid? actorUserId,
          [FromQuery] string? actorEmail,
          [FromQuery] string? action,
          [FromQuery] string? targetType,
          [FromQuery] string? targetId,
          [FromQuery] DateTimeOffset? fromUtc,
          [FromQuery] DateTimeOffset? toUtc,
          [FromQuery] int? page,
          [FromQuery] int? pageSize,
          ListAdminAuditLogsQuery query,
          CancellationToken ct) =>
        {
          var filter = new ListAdminAuditLogsFilter(
            actorUserId,
            actorEmail,
            action,
            targetType,
            targetId,
            fromUtc,
            toUtc,
            page ?? 1,
            pageSize ?? 20);

          var result = await query.ExecuteAsync(filter, ct);
          return result.IsSuccess ? Results.Ok(ToContract(result.Value)) : BackofficeEndpoints.ToProblem(result.Error);
        })
      .WithName("BackofficeListAuditLogs")
      .WithSummary("Consulta paginada e filtrável da trilha de auditoria administrativa")
      .WithDescription("Permite filtrar registros imutáveis de backoffice.AdminAuditLogs por ator, ação, alvo e janela de tempo.")
      .Produces<AdminAuditLogPageContract>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);
  }

  private static AdminSubscriptionSummaryContract ToContract(SubscriptionAdminSummary sub) =>
    new(
      sub.SubscriptionId,
      sub.HasActiveAccess,
      sub.PlanCode,
      sub.Status,
      sub.Provider,
      sub.ExternalSubscriptionId,
      sub.CurrentPeriodEndUtc,
      sub.UpdatedAtUtc);

  private static AdminUserListPageContract ToContract(AdminUserListPage page) =>
    new(
      page.Items
        .Select(u => new AdminUserListItemContract(
          u.UserId,
          u.Email,
          u.DisplayName,
          u.Status,
          u.Role,
          u.CreatedAtUtc,
          u.LastLoginAtUtc,
          u.SuspendedAtUtc,
          u.SuspensionReason,
          u.Subscription is null ? null : ToContract(u.Subscription)))
        .ToList(),
      page.Page,
      page.PageSize,
      page.TotalCount);

  private static AdminUser360Contract ToContract(AdminUser360Detail detail) =>
    new(
      new AdminUserAccountDetailContract(
        detail.Account.UserId,
        detail.Account.Email,
        detail.Account.DisplayName,
        detail.Account.HasPassword,
        detail.Account.Status,
        detail.Account.Role,
        detail.Account.CreatedAtUtc,
        detail.Account.LastLoginAtUtc,
        detail.Account.SuspendedAtUtc,
        detail.Account.SuspensionReason,
        detail.Account.LinkedProviders,
        detail.Account.ActiveRefreshTokenCount,
        detail.Account.FavoritesCount,
        detail.Account.RosaryCompletionsCount,
        detail.Account.DevotionalActivitiesCount),
      new AdminUserSubscriptionDetailContract(
        detail.Subscription.CurrentSubscription is null ? null : ToContract(detail.Subscription.CurrentSubscription),
        detail.Subscription.RecentWebhooks
          .Select(w => new AdminWebhookEventContract(w.Provider, w.ExternalEventId, w.EventType, w.ProcessedAtUtc))
          .ToList(),
        detail.Subscription.ExternalCustomerId),
      ToContract(detail.Assistant));

  private static AdminUserAssistantQuotaContract ToContract(AssistantUserQuotaStatusDto quota) =>
    new(
      quota.UserId,
      quota.SessionCount,
      quota.DailyMessageCount,
      quota.MonthlyTokensUsed,
      quota.MonthlyEstimatedCostUsd,
      quota.DefaultDailyMessageQuota,
      quota.DefaultMonthlyTokenQuota,
      quota.EffectiveDailyMessageQuota,
      quota.EffectiveMonthlyTokenQuota,
      quota.ActiveOverride is null
        ? null
        : new AdminActiveQuotaOverrideContract(
          quota.ActiveOverride.DailyMessageQuota,
          quota.ActiveOverride.MonthlyTokenQuota,
          quota.ActiveOverride.ExpiresAtUtc,
          quota.ActiveOverride.Reason,
          quota.ActiveOverride.UpdatedAtUtc,
          quota.ActiveOverride.UpdatedByUserId));

  private static AdminUserLifecycleContract ToContract(AccountAdminLifecycleResult lifecycle) =>
    new(
      lifecycle.UserId,
      lifecycle.Email,
      lifecycle.Status,
      lifecycle.SuspendedAtUtc,
      lifecycle.SuspensionReason,
      lifecycle.RevokedClientRefreshTokens);

  private static AdminUserSessionsRevokedContract ToContract(AdminUserSessionsRevokedResult revoked) =>
    new(revoked.UserId, revoked.RevokedClientRefreshTokens, revoked.RevokedBackofficeRefreshTokens);

  private static AdminUserRoleChangedContract ToContract(AccountAdminRoleChangeResult changed) =>
    new(changed.UserId, changed.Email, changed.PreviousRole, changed.NewRole);

  private static AdminAuditLogPageContract ToContract(ListAdminAuditLogsPage page) =>
    new(
      page.Items
        .Select(e => new AdminAuditLogItemContract(
          e.Id,
          e.OccurredAtUtc,
          e.ActorUserId,
          e.ActorEmail,
          e.Action,
          e.TargetType,
          e.TargetId,
          e.Reason,
          e.MetadataJson,
          e.IpAddress))
        .ToList(),
      page.Page,
      page.PageSize,
      page.TotalCount);
}
