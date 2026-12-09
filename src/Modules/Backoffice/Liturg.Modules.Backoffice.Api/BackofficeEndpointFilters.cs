using System.Security.Claims;
using Liturg.Modules.Backoffice.Application;
using Liturg.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Modules.Backoffice.Api;

/// <summary>
/// Filtros HTTP aplicados aos endpoints administrativos do Backoffice (ADR-0042).
/// </summary>
internal static class BackofficeEndpointFilters
{
  /// <summary>
  /// Impõe <c>Cache-Control: no-store</c> em todas as respostas do Backoffice para evitar cache de credenciais ou dados operacionais.
  /// </summary>
  public static async ValueTask<object?> ApplyNoStoreAsync(
    EndpointFilterInvocationContext context,
    EndpointFilterDelegate next)
  {
    context.HttpContext.Response.Headers.CacheControl = "no-store";
    context.HttpContext.Response.Headers.Pragma = "no-cache";
    return await next(context);
  }

  /// <summary>
  /// Verifica em tempo real se o operador autenticado pelo esquema <c>BackofficeBearer</c> permanece ativo e com papel administrativo.
  /// </summary>
  public static async ValueTask<object?> EnforceActiveOperatorAsync(
    EndpointFilterInvocationContext context,
    EndpointFilterDelegate next)
  {
    var userId = TryGetUserId(context.HttpContext.User);
    if (userId is null)
    {
      return BackofficeEndpoints.ToProblem(
        new Error("backoffice.unauthorized", "Autenticação administrativa necessária.", ErrorType.Unauthorized));
    }

    var getOperator = context.HttpContext.RequestServices.GetRequiredService<GetCurrentBackofficeOperator>();
    var operatorResult = await getOperator.ExecuteAsync(userId.Value, context.HttpContext.RequestAborted);
    if (operatorResult.IsFailure)
    {
      return BackofficeEndpoints.ToProblem(operatorResult.Error);
    }

    return await next(context);
  }

  /// <summary>
  /// Extrai o identificador GUID do operador a partir das claims <c>sub</c> ou <see cref="ClaimTypes.NameIdentifier"/>.
  /// </summary>
  public static Guid? TryGetUserId(ClaimsPrincipal principal)
  {
    var raw = principal.FindFirstValue(ClaimTypes.NameIdentifier)
      ?? principal.FindFirstValue("sub");

    return Guid.TryParse(raw, out var id) && id != Guid.Empty ? id : null;
  }

  /// <summary>
  /// Extrai o e-mail do operador a partir das claims do JWT administrativo.
  /// </summary>
  public static string GetEmail(ClaimsPrincipal principal) =>
    principal.FindFirstValue(ClaimTypes.Email)
    ?? principal.FindFirstValue("email")
    ?? "desconhecido";
}
