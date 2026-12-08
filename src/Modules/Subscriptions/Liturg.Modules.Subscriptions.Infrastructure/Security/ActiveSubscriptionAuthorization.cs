using System.Security.Claims;
using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.Modules.Subscriptions.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;

namespace Liturg.Modules.Subscriptions.Infrastructure.Security;

/// <summary>
/// Requisito de autorização que exige assinatura ativa verificada no servidor (ADR-0034).
/// </summary>
public sealed class ActiveSubscriptionRequirement : IAuthorizationRequirement;

/// <summary>
/// Manipulador de autorização que consulta <see cref="ISubscriptionAccessService"/> para o usuário autenticado.
/// </summary>
public sealed class ActiveSubscriptionAuthorizationHandler(
  ISubscriptionAccessService subscriptionAccessService) : AuthorizationHandler<ActiveSubscriptionRequirement>
{
  /// <inheritdoc />
  protected override async Task HandleRequirementAsync(
    AuthorizationHandlerContext context,
    ActiveSubscriptionRequirement requirement)
  {
    var subject = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
      ?? context.User.FindFirstValue("sub");

    if (!Guid.TryParse(subject, out var userId) || userId == Guid.Empty)
    {
      return;
    }

    var result = await subscriptionAccessService.HasActiveSubscriptionAsync(userId);
    if (result.IsSuccess && result.Value.HasActiveAccess)
    {
      context.Succeed(requirement);
    }
  }
}

/// <summary>
/// Traduz falhas da política <c>RequireActiveSubscription</c> para <c>403 Forbidden</c> padronizado em <c>ProblemDetails</c> (ADR-0006 / ADR-0034).
/// </summary>
public sealed class SubscriptionAuthorizationMiddlewareResultHandler : IAuthorizationMiddlewareResultHandler
{
  private readonly AuthorizationMiddlewareResultHandler _defaultHandler = new();

  /// <inheritdoc />
  public async Task HandleAsync(
    RequestDelegate next,
    HttpContext context,
    AuthorizationPolicy policy,
    PolicyAuthorizationResult authorizeResult)
  {
    if (authorizeResult.Forbidden
        && authorizeResult.AuthorizationFailure?.FailedRequirements.OfType<ActiveSubscriptionRequirement>().Any() == true)
    {
      var error = SubscriptionErrors.InactiveSubscription;
      context.Response.StatusCode = StatusCodes.Status403Forbidden;

      await context.Response.WriteAsJsonAsync(
        new
        {
          type = "https://tools.ietf.org/html/rfc9110#section-15.5.4",
          title = error.Message,
          status = StatusCodes.Status403Forbidden,
          code = error.Code,
          errorType = error.ErrorType.ToString()
        },
        options: null,
        contentType: "application/problem+json",
        cancellationToken: context.RequestAborted);
      return;
    }

    await _defaultHandler.HandleAsync(next, context, policy, authorizeResult);
  }
}
