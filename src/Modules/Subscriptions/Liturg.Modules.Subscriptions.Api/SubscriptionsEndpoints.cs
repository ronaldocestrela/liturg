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

    group.MapGet(
        "/planos",
        (ListSubscriptionPlansQuery query) =>
        {
          var result = query.Execute();
          return result.IsSuccess
            ? Results.Ok(SubscriptionPlansResponse.FromDto(result.Value))
            : ToProblem(result);
        })
      .AllowAnonymous()
      .RequireRateLimiting("anonimo")
      .WithName("ListarPlanosAssinatura")
      .WithSummary("Lista os planos de assinatura disponíveis para contratação na Web")
      .WithDescription("Retorna periodicidade, valor formatado, dias de trial e se o gateway Web está habilitado, sem expor identificadores internos de preço do provedor.")
      .Produces<SubscriptionPlansResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    var authenticated = group
      .MapGroup("")
      .RequireAuthorization()
      .RequireRateLimiting("autenticado");

    authenticated.MapPost(
        "/checkout",
        async (
          HttpContext httpContext,
          CreateCheckoutSessionRequest body,
          CreateSubscriptionCheckoutCommand command,
          CancellationToken ct) =>
        {
          var userId = SubscriptionsHttpUser.TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          var email = SubscriptionsHttpUser.TryGetEmail(httpContext.User);
          var result = await command.ExecuteAsync(
            userId.Value,
            email,
            body.PlanCode,
            body.ReturnPath,
            ct);

          return result.IsSuccess
            ? Results.Ok(CreateCheckoutSessionResponse.FromDto(result.Value))
            : ToProblem(result);
        })
      .WithName("CriarSessaoCheckoutAssinatura")
      .WithSummary("Cria uma sessão autenticada de checkout recorrente na Stripe")
      .WithDescription("Inicia uma Checkout Session (mode: subscription) com Dynamic Payment Methods, vínculo de BillingCustomer e validação estrita da rota de retorno. Retorna 409 Conflict caso o usuário já possua assinatura vigente.")
      .Produces<CreateCheckoutSessionResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status409Conflict)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    authenticated.MapPost(
        "/portal",
        async (
          HttpContext httpContext,
          CreatePortalSessionRequest? body,
          CreateCustomerPortalSessionCommand command,
          CancellationToken ct) =>
        {
          var userId = SubscriptionsHttpUser.TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          var result = await command.ExecuteAsync(
            userId.Value,
            body?.ReturnPath,
            ct);

          return result.IsSuccess
            ? Results.Ok(CreatePortalSessionResponse.FromDto(result.Value))
            : ToProblem(result);
        })
      .WithName("CriarSessaoPortalAssinante")
      .WithSummary("Cria uma sessão autenticada no Portal do Assinante (Stripe Customer Portal)")
      .WithDescription("Gera uma URL temporária para o assinante gerenciar cartão, baixar faturas, alterar plano (Mensal/Anual) ou cancelar/reativar a assinatura sem coletar dados de pagamento no LITURG.")
      .Produces<CreatePortalSessionResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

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
      .ProducesProblem(StatusCodes.Status403Forbidden)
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
            : ToWebhookProblem(result);
        })
      .AllowAnonymous()
      .RequireRateLimiting("webhook")
      .WithName("ReceberWebhookAssinatura")
      .WithSummary("Recebe e processa notificações assíncronas (webhooks) dos provedores de pagamento")
      .WithDescription("Valida assinatura criptográfica obrigatória (HMAC/JWS), suporta a matriz completa de 8 eventos Stripe na API 2026-06-24.dahlia com enriquecimento sob demanda e aplica transições de assinatura de forma idempotente. Retorna 503 apenas em falhas transitórias de integração para retentativa automática.")
      .Produces<WebhookAckResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
      .ProducesProblem(StatusCodes.Status429TooManyRequests)
      .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    return endpoints;
  }

  private static IResult ToWebhookProblem<T>(Result<T> result)
  {
    if (string.Equals(result.Error.Code, SubscriptionErrors.WebhookEnrichmentFailed.Code, StringComparison.Ordinal))
    {
      return Results.Problem(
        title: result.Error.Message,
        statusCode: StatusCodes.Status503ServiceUnavailable,
        extensions: new Dictionary<string, object?>
        {
          ["code"] = result.Error.Code,
          ["errorType"] = result.Error.ErrorType.ToString()
        });
    }

    return ToProblem(result);
  }

  private static IResult ToProblem(Result result)
  {
    var status = string.Equals(
      result.Error.Code,
      SubscriptionErrors.ActiveSubscriptionAlreadyExists.Code,
      StringComparison.Ordinal)
      ? StatusCodes.Status409Conflict
      : ErrorHttpStatus.From(result);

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
