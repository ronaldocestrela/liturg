using System.Security.Claims;
using Liturg.Modules.Account.Domain;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Modules.Account.Infrastructure.Security;

/// <summary>
/// Middleware que bloqueia requisições autenticadas de contas suspensas retornando <c>403 Forbidden</c>
/// no formato padronizado <c>ProblemDetails</c> (ADR-0043).
/// </summary>
public sealed class SuspendedAccountMiddleware(RequestDelegate next)
{
  /// <summary>
  /// Verifica o status operacional do usuário autenticado antes de avançar para autorização e execução do endpoint.
  /// </summary>
  /// <param name="context">Contexto HTTP da requisição corrente.</param>
  public async Task InvokeAsync(HttpContext context)
  {
    if (context.User.Identity?.IsAuthenticated == true)
    {
      var subject = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? context.User.FindFirstValue("sub");

      if (Guid.TryParse(subject, out var userId) && userId != Guid.Empty)
      {
        var repository = context.RequestServices.GetService<IAccountRepository>();
        if (repository is not null)
        {
          var status = await repository.GetAccountStatusAsync(userId, context.RequestAborted);
          if (status == AccountStatus.Suspended)
          {
            var error = AccountErrors.AccountSuspended;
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
        }
      }
    }

    await next(context);
  }
}

/// <summary>
/// Extensões de pipeline HTTP para aplicação do bloqueio de contas suspensas no host.
/// </summary>
public static class AccountStatusMiddlewareExtensions
{
  /// <summary>
  /// Registra <see cref="SuspendedAccountMiddleware"/> no pipeline HTTP (deve ser invocado após <c>UseAuthentication</c>).
  /// </summary>
  /// <param name="app">Construtor do pipeline HTTP.</param>
  /// <returns>A própria instância de <see cref="IApplicationBuilder"/> para encadeamento.</returns>
  public static IApplicationBuilder UseAccountStatusEnforcement(this IApplicationBuilder app)
  {
    ArgumentNullException.ThrowIfNull(app);
    return app.UseMiddleware<SuspendedAccountMiddleware>();
  }
}
