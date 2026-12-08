using Liturg.Modules.Subscriptions.Application;
using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;

namespace Liturg.Modules.Subscriptions.Api;

/// <summary>
/// Endpoints Minimal API do módulo Subscriptions.
/// </summary>
public static class SubscriptionsEndpoints
{
  /// <summary>
  /// Registra as rotas do módulo de assinaturas e entitlements no host HTTP.
  /// </summary>
  /// <param name="endpoints">Construtor de rotas da aplicação.</param>
  /// <returns>O próprio <see cref="IEndpointRouteBuilder"/> para encadeamento.</returns>
  public static IEndpointRouteBuilder MapSubscriptionsEndpoints(this IEndpointRouteBuilder endpoints)
  {
    ArgumentNullException.ThrowIfNull(endpoints);

    var group = endpoints
      .MapGroup("/assinaturas")
      .WithTags("Assinaturas")
      .AddEndpointFilter(SubscriptionsNoStoreEndpointFilter.InvokeAsync);

    var authenticated = group
      .MapGroup("")
      .RequireAuthorization()
      .RequireRateLimiting("autenticado");

    authenticated.MapGet(
        "/atual",
        async (HttpContext httpContext, GetCurrentSubscriptionQuery query, CancellationToken ct) =>
        {
          var userId = SubscriptionsHttpUser.TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          var result = await query.ExecuteAsync(userId.Value, ct);
          return result.IsSuccess
            ? Results.Ok(CurrentSubscriptionResponse.FromDto(result.Value))
            : ToProblem(result);
        })
      .WithName("ObterAssinaturaAtual")
      .WithSummary("Consulta o estado atual da assinatura do usuário autenticado")
      .WithDescription("Retorna metadados de entitlement para controle de interface (paywall e ocultação de anúncios). Não substitui a validação no servidor.")
      .Produces<CurrentSubscriptionResponse>(StatusCodes.Status200OK)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    authenticated.MapPost(
        "/recibos/verificar",
        async (
          HttpContext httpContext,
          VerifyReceiptRequest body,
          VerifyAndSyncStoreReceiptCommand command,
          CancellationToken ct) =>
        {
          var userId = SubscriptionsHttpUser.TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          var providerResult = SubscriptionProviderParser.Parse(body.Provider);
          if (providerResult.IsFailure)
          {
            return ToProblem(providerResult);
          }

          var result = await command.ExecuteAsync(
            userId.Value,
            providerResult.Value,
            body.ReceiptToken,
            body.ProductId,
            ct);

          return result.IsSuccess
            ? Results.Ok(CurrentSubscriptionResponse.FromDto(result.Value))
            : ToProblem(result);
        })
      .WithName("VerificarReciboAssinatura")
      .WithSummary("Valida recibo pós-compra e sincroniza a assinatura no servidor")
      .WithDescription("Consulta o provedor informado (Stripe, Google Play ou Apple App Store) para liberar o acesso imediatamente após a compra.")
      .Produces<CurrentSubscriptionResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    authenticated.MapGet(
        "/acesso",
        async (HttpContext httpContext, ISubscriptionAccessService accessService, CancellationToken ct) =>
        {
          var userId = SubscriptionsHttpUser.TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          var result = await accessService.HasActiveSubscriptionAsync(userId.Value, ct);
          return result.IsSuccess
            ? Results.Ok(SubscriptionAccessResponse.FromDto(result.Value))
            : ToProblem(result);
        })
      .RequireAuthorization(SubscriptionPolicies.RequireActiveSubscription)
      .WithName("ValidarAcessoAssinante")
      .WithSummary("Valida se o usuário autenticado possui assinatura ativa")
      .WithDescription("Protegido pela política RequireActiveSubscription; retorna 200 OK com o resumo do plano ou 403 Forbidden (ProblemDetails) quando inativo.")
      .Produces<SubscriptionAccessResponse>(StatusCodes.Status200OK)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    group.MapPost(
        "/webhooks/{provedor}",
        async (
          string provedor,
          HttpRequest request,
          ProcessSubscriptionWebhookCommand command,
          CancellationToken ct) =>
        {
          var providerResult = SubscriptionProviderParser.Parse(provedor);
          if (providerResult.IsFailure)
          {
            return ToProblem(providerResult);
          }

          using var reader = new StreamReader(request.Body);
          var rawPayload = await reader.ReadToEndAsync(ct);

          var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
          foreach (var header in request.Headers)
          {
            headers[header.Key] = header.Value.ToString();
          }

          var result = await command.ExecuteAsync(providerResult.Value, rawPayload, headers, ct);
          return result.IsSuccess
            ? Results.Ok(WebhookAckResponse.FromResult(result.Value))
            : ToProblem(result);
        })
      .AllowAnonymous()
      .RequireRateLimiting("webhook")
      .WithName("ReceberWebhookAssinatura")
      .WithSummary("Recebe e processa notificações assíncronas (webhooks) dos provedores de pagamento")
      .WithDescription("Valida assinatura criptográfica obrigatória (HMAC/JWS) e aplica transições de assinatura de forma idempotente.")
      .Produces<WebhookAckResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    return endpoints;
  }

  private static IResult ToProblem(Result result)
  {
    var status = ErrorHttpStatus.From(result);
    return Results.Problem(
      title: result.Error.Message,
      statusCode: status,
      extensions: new Dictionary<string, object?>
      {
        ["code"] = result.Error.Code,
        ["errorType"] = result.Error.ErrorType.ToString()
      });
  }

  private static IResult ToProblem<T>(Result<T> result) => ToProblem(Result.Failure(result.Error));
}
