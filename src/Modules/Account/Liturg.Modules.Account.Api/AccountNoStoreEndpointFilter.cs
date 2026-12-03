using Microsoft.AspNetCore.Http;

namespace Liturg.Modules.Account.Api;

/// <summary>
/// Garante <c>Cache-Control: no-store</c> em todas as rotas de conta (ADR-0022).
/// </summary>
internal static class AccountNoStoreEndpointFilter
{
  /// <summary>
  /// Aplica o header antes de executar o endpoint.
  /// </summary>
  public static ValueTask<object?> InvokeAsync(
    EndpointFilterInvocationContext context,
    EndpointFilterDelegate next)
  {
    context.HttpContext.Response.Headers.CacheControl = "no-store";
    return next(context);
  }
}