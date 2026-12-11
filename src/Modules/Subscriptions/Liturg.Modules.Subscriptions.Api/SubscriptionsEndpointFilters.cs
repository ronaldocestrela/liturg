using System.Security.Claims;
using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.Modules.Subscriptions.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Modules.Subscriptions.Api;

/// <summary>
/// Utilitário para extrair o identificador do usuário autenticado a partir das claims do <see cref="HttpContext"/>.
/// </summary>
public static class SubscriptionsHttpUser
{
  /// <summary>
  /// Obtém o <see cref="Guid"/> do usuário autenticado ou <c>null</c> quando ausente ou inválido.
  /// </summary>
  public static Guid? TryGetUserId(ClaimsPrincipal user)
  {
    var subject = user.FindFirstValue(ClaimTypes.NameIdentifier)
      ?? user.FindFirstValue("sub");
    return Guid.TryParse(subject, out var id) && id != Guid.Empty ? id : null;
  }

  /// <summary>
  /// Obtém o e-mail do usuário autenticado a partir das claims do JWT, quando presente.
  /// </summary>
  public static string? TryGetEmail(ClaimsPrincipal user)
  {
    var email = user.FindFirstValue(ClaimTypes.Email)
      ?? user.FindFirstValue("email");
    return string.IsNullOrWhiteSpace(email) ? null : email.Trim();
  }
}

/// <summary>
/// Filtro que desabilita cache intermediário nas respostas sensíveis do módulo Subscriptions.
/// </summary>
public static class SubscriptionsNoStoreEndpointFilter
{
  /// <summary>
  /// Aplica o cabeçalho <c>Cache-Control: no-store</c> antes de retornar a resposta do endpoint.
  /// </summary>
  public static ValueTask<object?> InvokeAsync(
    EndpointFilterInvocationContext context,
    EndpointFilterDelegate next)
  {
    context.HttpContext.Response.Headers.CacheControl = "no-store";
    return next(context);
  }
}

/// <summary>
/// Filtro de endpoint Minimal API que exige assinatura ativa no servidor retornando <c>403 Forbidden</c> em <c>ProblemDetails</c> (ADR-0034).
/// </summary>
public sealed class ActiveSubscriptionEndpointFilter : IEndpointFilter
{
  /// <inheritdoc />
  public async ValueTask<object?> InvokeAsync(
    EndpointFilterInvocationContext context,
    EndpointFilterDelegate next)
  {
    var userId = SubscriptionsHttpUser.TryGetUserId(context.HttpContext.User);
    if (userId is null)
    {
      return Results.Unauthorized();
    }

    var accessService = context.HttpContext.RequestServices.GetRequiredService<ISubscriptionAccessService>();
    var accessResult = await accessService.HasActiveSubscriptionAsync(
      userId.Value,
      context.HttpContext.RequestAborted);

    if (accessResult.IsFailure)
    {
      return Results.Problem(
        title: accessResult.Error.Message,
        statusCode: Liturg.SharedKernel.ErrorHttpStatus.From(accessResult),
        extensions: new Dictionary<string, object?>
        {
          ["code"] = accessResult.Error.Code,
          ["errorType"] = accessResult.Error.ErrorType.ToString()
        });
    }

    if (!accessResult.Value.HasActiveAccess)
    {
      var error = SubscriptionErrors.InactiveSubscription;
      return Results.Problem(
        title: error.Message,
        statusCode: StatusCodes.Status403Forbidden,
        extensions: new Dictionary<string, object?>
        {
          ["code"] = error.Code,
          ["errorType"] = error.ErrorType.ToString()
        });
    }

    return await next(context);
  }
}
