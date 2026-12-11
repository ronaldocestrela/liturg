using Liturg.Modules.Backoffice.Application;
using Liturg.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;

namespace Liturg.Modules.Backoffice.Api;

/// <summary>
/// Endpoints Minimal API do módulo Backoffice sob <c>/api/v1/admin</c> (ADR-0041 e ADR-0042).
/// </summary>
public static class BackofficeEndpoints
{
  /// <summary>
  /// Registra as rotas administrativas do Backoffice com CORS, rate limiting e políticas RBAC dedicados.
  /// </summary>
  /// <param name="endpoints">Construtor de rotas do host ASP.NET Core.</param>
  /// <returns>A própria instância de <see cref="IEndpointRouteBuilder"/> para encadeamento.</returns>
  public static IEndpointRouteBuilder MapBackofficeEndpoints(this IEndpointRouteBuilder endpoints)
  {
    var admin = endpoints
      .MapGroup("/api/v1/admin")
      .RequireCors(BackofficeAuthConstants.CorsPolicyName)
      .AddEndpointFilter(BackofficeEndpointFilters.ApplyNoStoreAsync);

    var authPublic = admin
      .MapGroup("/auth")
      .WithTags("Backoffice Auth")
      .RequireRateLimiting(BackofficeAuthConstants.AuthRateLimitPolicyName);

    authPublic.MapPost(
        "/login",
        async (
          BackofficeLoginRequest body,
          HttpContext httpContext,
          SignInBackofficeOperator useCase,
          CancellationToken ct) =>
        {
          var ip = httpContext.Connection.RemoteIpAddress?.ToString();
          var result = await useCase.ExecuteAsync(body.Email, body.Password, ip, ct);
          return result.IsSuccess ? Results.Ok(ToContract(result.Value)) : ToProblem(result.Error);
        })
      .WithName("BackofficeLogin")
      .WithSummary("Autentica um operador administrativo no Backoffice")
      .WithDescription("Valida e-mail e senha de contas com papel Analyst, Support ou Admin e emite JWT exclusivo com audiência liturg-backoffice.")
      .Produces<BackofficeSessionContract>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    authPublic.MapPost(
        "/refresh",
        async (
          BackofficeRefreshRequest body,
          RefreshBackofficeSession useCase,
          CancellationToken ct) =>
        {
          var result = await useCase.ExecuteAsync(body.RefreshToken, ct);
          return result.IsSuccess ? Results.Ok(ToContract(result.Value)) : ToProblem(result.Error);
        })
      .WithName("BackofficeRefresh")
      .WithSummary("Renova a sessão administrativa com refresh token rotativo")
      .WithDescription("Troca um refresh token válido do Backoffice por um novo par de tokens, revalidando status ativo e papel administrativo.")
      .Produces<BackofficeSessionContract>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    var authProtected = admin
      .MapGroup("/auth")
      .WithTags("Backoffice Auth")
      .RequireAuthorization(BackofficeAuthConstants.PolicyRead)
      .RequireRateLimiting(BackofficeAuthConstants.RateLimitPolicyName)
      .AddEndpointFilter(BackofficeEndpointFilters.EnforceActiveOperatorAsync);

    authProtected.MapPost(
        "/logout",
        async (
          BackofficeRefreshRequest body,
          HttpContext httpContext,
          SignOutBackofficeOperator useCase,
          CancellationToken ct) =>
        {
          var userId = BackofficeEndpointFilters.TryGetUserId(httpContext.User)!.Value;
          var email = BackofficeEndpointFilters.GetEmail(httpContext.User);
          var ip = httpContext.Connection.RemoteIpAddress?.ToString();
          var result = await useCase.ExecuteAsync(userId, email, body.RefreshToken, ip, ct);
          return result.IsSuccess ? Results.NoContent() : ToProblem(result.Error);
        })
      .WithName("BackofficeLogout")
      .WithSummary("Encerra a sessão administrativa revogando o refresh token")
      .WithDescription("Revoga o refresh token do Backoffice informado e registra o logout na trilha de auditoria.")
      .Produces(StatusCodes.Status204NoContent)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    authProtected.MapGet(
        "/me",
        async (
          HttpContext httpContext,
          GetCurrentBackofficeOperator useCase,
          CancellationToken ct) =>
        {
          var userId = BackofficeEndpointFilters.TryGetUserId(httpContext.User)!.Value;
          var result = await useCase.ExecuteAsync(userId, ct);
          return result.IsSuccess ? Results.Ok(ToContract(result.Value)) : ToProblem(result.Error);
        })
      .WithName("BackofficeMe")
      .WithSummary("Retorna o perfil e o papel do operador administrativo autenticado")
      .WithDescription("Valida o JWT com audiência liturg-backoffice e devolve identidade e papel atual do operador.")
      .Produces<BackofficeOperatorContract>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    BackofficeUserEndpoints.MapUserAndAuditEndpoints(admin);
    BackofficeLlmEndpoints.MapLlmAnalyticsEndpoints(admin);

    return endpoints;
  }

  /// <summary>
  /// Converte um <see cref="Error"/> de domínio/aplicação em resposta HTTP <c>ProblemDetails</c> padronizada.
  /// </summary>
  internal static IResult ToProblem(Error error)
  {
    var status = ErrorHttpStatus.From(error.ErrorType);
    return Results.Problem(
      title: error.Message,
      statusCode: status,
      extensions: new Dictionary<string, object?>
      {
        ["code"] = error.Code,
        ["errorType"] = error.ErrorType.ToString()
      });
  }

  private static BackofficeSessionContract ToContract(BackofficeSessionResponse response) =>
    new(
      response.AccessToken,
      response.RefreshToken,
      response.ExpiresInSeconds,
      ToContract(response.Operator));

  private static BackofficeOperatorContract ToContract(BackofficeOperatorProfile profile) =>
    new(profile.UserId, profile.Email, profile.DisplayName, profile.Role);
}
