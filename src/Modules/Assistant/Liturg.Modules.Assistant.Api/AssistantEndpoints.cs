using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Security.Claims;
using Liturg.Modules.Assistant.Application.Chat;
using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;

namespace Liturg.Modules.Assistant.Api;

/// <summary>
/// Endpoints Minimal API (REST e SSE) do módulo Assistant.
/// </summary>
public static class AssistantEndpoints
{
  /// <summary>
  /// Registra as rotas do módulo do assistente conversacional no host HTTP (ADRs 0032, 0034, 0035 e 0038).
  /// </summary>
  /// <param name="endpoints">Construtor de rotas da aplicação.</param>
  /// <returns>O próprio <see cref="IEndpointRouteBuilder"/> para encadeamento.</returns>
  public static IEndpointRouteBuilder MapAssistantEndpoints(this IEndpointRouteBuilder endpoints)
  {
    ArgumentNullException.ThrowIfNull(endpoints);

    var sessions = endpoints
      .MapGroup("/api/v1/assistant/sessions")
      .WithTags("Assistente")
      .RequireAuthorization(SubscriptionPolicies.RequireActiveSubscription)
      .AddEndpointFilter(ApplyNoStoreHeaderAsync);

    sessions.MapPost(
        "",
        async (
          HttpContext httpContext,
          CreateChatSessionRequest? body,
          CreateChatSessionCommand command,
          CancellationToken ct) =>
        {
          var userId = TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          var result = await command.ExecuteAsync(userId.Value, body?.Title, ct);
          if (result.IsFailure)
          {
            return ToProblem(result);
          }

          var response = ChatSessionSummaryResponse.FromDto(result.Value);
          return Results.Created($"/api/v1/assistant/sessions/{response.Id}", response);
        })
      .RequireRateLimiting("autenticado")
      .WithName("CriarSessaoAssistente")
      .WithSummary("Cria uma nova sessão de conversa com o Assistente Bíblico e Catequético")
      .WithDescription("Exclusivo para assinantes ativos. Inicializa uma sessão vazia no histórico do usuário autenticado.")
      .Produces<ChatSessionSummaryResponse>(StatusCodes.Status201Created)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    sessions.MapGet(
        "",
        async (
          HttpContext httpContext,
          int? limit,
          ListUserSessionsQuery query,
          CancellationToken ct) =>
        {
          var userId = TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          var result = await query.ExecuteAsync(userId.Value, limit ?? ListUserSessionsQuery.DefaultLimit, ct);
          return result.IsSuccess
            ? Results.Ok(result.Value.Select(ChatSessionSummaryResponse.FromDto).ToArray())
            : ToProblem(result);
        })
      .RequireRateLimiting("autenticado")
      .WithName("ListarSessoesAssistente")
      .WithSummary("Lista o histórico de conversas do assinante autenticado")
      .WithDescription("Retorna as sessões ordenadas da interação mais recente para a mais antiga.")
      .Produces<IReadOnlyList<ChatSessionSummaryResponse>>(StatusCodes.Status200OK)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    sessions.MapGet(
        "/{id:guid}",
        async (
          Guid id,
          HttpContext httpContext,
          GetSessionMessagesQuery query,
          CancellationToken ct) =>
        {
          var userId = TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          var result = await query.ExecuteAsync(userId.Value, id, ct);
          return result.IsSuccess
            ? Results.Ok(ChatSessionDetailResponse.FromDto(result.Value))
            : ToProblem(result);
        })
      .RequireRateLimiting("autenticado")
      .WithName("ObterSessaoAssistente")
      .WithSummary("Obtém as mensagens e citações verificáveis de uma conversa do Assistente")
      .WithDescription("Retorna 404 Not Found quando a conversa não existe ou pertence a outro usuário.")
      .Produces<ChatSessionDetailResponse>(StatusCodes.Status200OK)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    sessions.MapPost(
        "/{id:guid}/messages/stream",
        async (
          Guid id,
          HttpContext httpContext,
          SendMessageRequest body,
          StreamAssistantReplyQuery query,
          CancellationToken ct) =>
        {
          var userId = TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          // Fase 1 (pré-stream): valida assinatura, pergunta, posse da sessão e cotas antes de abrir o stream SSE.
          var preparedResult = await query.PrepareAsync(userId.Value, id, body?.Content, ct);
          if (preparedResult.IsFailure)
          {
            return ToProblem(preparedResult);
          }

          // ADR-0035: desabilita cache e buffering em proxies reversos antes de iniciar o stream text/event-stream.
          httpContext.Response.Headers.CacheControl = "no-store";
          httpContext.Response.Headers["X-Accel-Buffering"] = "no";

          return TypedResults.ServerSentEvents(
            StreamAsSseItemsAsync(query, preparedResult.Value, httpContext.RequestAborted));
        })
      .RequireRateLimiting("assistente")
      .WithName("EnviarMensagemAssistenteStream")
      .WithSummary("Envia uma pergunta ao Assistente e recebe a resposta progressiva via Server-Sent Events (SSE)")
      .WithDescription(
        "Erros pré-stream (400, 401, 403, 404, 429) retornam ProblemDetails. " +
        "No sucesso (200 text/event-stream), emite eventos nomeados delta, citations, completed e error.")
      .Produces(StatusCodes.Status200OK, contentType: "text/event-stream")
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    sessions.MapDelete(
        "/{id:guid}",
        async (
          Guid id,
          HttpContext httpContext,
          DeleteChatSessionCommand command,
          CancellationToken ct) =>
        {
          var userId = TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          var result = await command.ExecuteAsync(userId.Value, id, ct);
          return result.IsSuccess
            ? Results.NoContent()
            : ToProblem(result);
        })
      .RequireRateLimiting("autenticado")
      .WithName("ExcluirSessaoAssistente")
      .WithSummary("Exclui uma conversa do histórico do assinante autenticado")
      .WithDescription("Remove a sessão e todas as suas mensagens em cascata. Retorna 404 quando não encontrada.")
      .Produces(StatusCodes.Status204NoContent)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    return endpoints;
  }

  private static async IAsyncEnumerable<SseItem<object>> StreamAsSseItemsAsync(
    StreamAssistantReplyQuery query,
    PreparedAssistantReply prepared,
    [EnumeratorCancellation] CancellationToken cancellationToken)
  {
    await foreach (var evt in query.StreamAsync(prepared, cancellationToken))
    {
      object payload = evt.EventType switch
      {
        AssistantStreamEvent.DeltaEvent => new AssistantDeltaEvent(evt.Delta ?? string.Empty),
        AssistantStreamEvent.CitationsEvent => new AssistantCitationsEvent(
          (evt.Citations ?? []).Select(SourceCitationResponse.FromDto).ToArray()),
        AssistantStreamEvent.CompletedEvent => new AssistantCompletedEvent(
          evt.MessageId ?? Guid.Empty,
          evt.TokensUsed ?? 0,
          evt.SessionTitle ?? prepared.Session.Title),
        _ => new AssistantErrorEvent(
          evt.ErrorCode ?? "assistant.chat.provider_unavailable",
          evt.ErrorMessage ?? "Não foi possível concluir a resposta do Assistente no momento.")
      };

      yield return new SseItem<object>(payload, evt.EventType);
    }
  }

  private static ValueTask<object?> ApplyNoStoreHeaderAsync(
    EndpointFilterInvocationContext context,
    EndpointFilterDelegate next)
  {
    context.HttpContext.Response.Headers.CacheControl = "no-store";
    return next(context);
  }

  private static Guid? TryGetUserId(ClaimsPrincipal user)
  {
    var subject = user.FindFirstValue(ClaimTypes.NameIdentifier)
      ?? user.FindFirstValue("sub");
    return Guid.TryParse(subject, out var id) && id != Guid.Empty ? id : null;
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
