using Liturg.Modules.Bible.Application.Challenge;
using Liturg.Modules.Bible.Application.Reading;
using Liturg.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;

namespace Liturg.Modules.Bible.Api;

/// <summary>
/// Mapeamento das Minimal APIs do módulo <c>Bible</c> sob o prefixo <c>/api/v1/biblia</c>.
/// </summary>
public static class BibleEndpoints
{
  /// <summary>
  /// Mapeia o grupo de rotas autenticadas do Desafio da Bíblia em 1 Ano e leitura de capítulos canônicos.
  /// </summary>
  /// <param name="endpoints">Construtor de rotas da aplicação.</param>
  /// <returns>O próprio <see cref="IEndpointRouteBuilder"/> para encadeamento.</returns>
  public static IEndpointRouteBuilder MapBibleEndpoints(this IEndpointRouteBuilder endpoints)
  {
    ArgumentNullException.ThrowIfNull(endpoints);

    var biblia = endpoints
      .MapGroup("/api/v1/biblia")
      .WithTags("Bíblia")
      .RequireAuthorization()
      .RequireRateLimiting("autenticado");

    var desafio = biblia
      .MapGroup("/desafio")
      .AddEndpointFilter(BibleNoStoreEndpointFilter.InvokeAsync);

    desafio.MapGet(
        "",
        async (
          HttpContext httpContext,
          DateOnly? referenceDate,
          GetActiveBibleChallengeQuery query,
          CancellationToken ct) =>
        {
          var userId = BibleHttpUser.TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          var result = await query.ExecuteAsync(userId.Value, referenceDate, ct);
          return result.IsSuccess
            ? Results.Ok(ActiveBibleChallengeResponse.FromDto(result.Value))
            : ToProblem(result);
        })
      .WithName("ObterDesafioBibliaAtivo")
      .WithSummary("Obtém o estado consolidado do Desafio da Bíblia em 1 Ano")
      .WithDescription("Retorna o ciclo ativo, leitura recomendada do dia, ritmo, streak, progresso por livro/Testamento e resumo do histórico da conta autenticada.")
      .Produces<ActiveBibleChallengeResponse>(StatusCodes.Status200OK)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    desafio.MapPost(
        "/iniciar",
        async (
          HttpContext httpContext,
          StartBibleChallengeRequest? body,
          StartBibleChallengeCommand command,
          CancellationToken ct) =>
        {
          var userId = BibleHttpUser.TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          var result = await command.ExecuteAsync(
            userId.Value,
            body?.StartDate,
            body?.ReferenceDate,
            ct);

          return result.IsSuccess
            ? Results.Created("/api/v1/biblia/desafio", ActiveBibleChallengeResponse.FromDto(result.Value))
            : ToProblem(result);
        })
      .WithName("IniciarDesafioBiblia")
      .WithSummary("Inicia um novo ciclo do Desafio da Bíblia em 1 Ano")
      .WithDescription("Cria um plano balanceado de 365 dias para os 1.301 capítulos canônicos. Retorna 422 quando já existe um ciclo ativo.")
      .Produces<ActiveBibleChallengeResponse>(StatusCodes.Status201Created)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    desafio.MapPost(
        "/reiniciar",
        async (
          HttpContext httpContext,
          RestartBibleChallengeRequest? body,
          RestartBibleChallengeCommand command,
          CancellationToken ct) =>
        {
          var userId = BibleHttpUser.TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          var result = await command.ExecuteAsync(
            userId.Value,
            body?.StartDate,
            body?.ReferenceDate,
            ct);

          return result.IsSuccess
            ? Results.Created("/api/v1/biblia/desafio", RestartBibleChallengeResponse.FromDto(result.Value))
            : ToProblem(result);
        })
      .WithName("ReiniciarDesafioBiblia")
      .WithSummary("Arquiva o ciclo ativo atual e inicia um novo ciclo do desafio")
      .WithDescription("Preserva o ciclo anterior no histórico da conta e cria atomicamente um novo plano de 365 dias a partir da data informada.")
      .Produces<RestartBibleChallengeResponse>(StatusCodes.Status201Created)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    desafio.MapGet(
        "/cronograma",
        async (
          HttpContext httpContext,
          int? page,
          int? pageSize,
          string? status,
          GetBibleChallengeScheduleQuery query,
          CancellationToken ct) =>
        {
          var userId = BibleHttpUser.TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          var result = await query.ExecuteAsync(userId.Value, page, pageSize, status, ct);
          return result.IsSuccess
            ? Results.Ok(BibleChallengeScheduleResponse.FromDto(result.Value))
            : ToProblem(result);
        })
      .WithName("ObterCronogramaDesafioBiblia")
      .WithSummary("Lista os dias do cronograma do ciclo ativo")
      .WithDescription("Retorna todos os dias do plano atual ou uma página filtrada por status ('todos', 'pendentes', 'concluidos') com o estado de cada capítulo.")
      .Produces<BibleChallengeScheduleResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    desafio.MapGet(
        "/dias/{dayNumber:int}",
        async (
          int dayNumber,
          HttpContext httpContext,
          GetBibleDayReadingQuery query,
          CancellationToken ct) =>
        {
          var userId = BibleHttpUser.TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          var result = await query.ExecuteAsync(userId.Value, dayNumber, ct);
          return result.IsSuccess
            ? Results.Ok(BibleDayReadingResponse.FromDto(result.Value))
            : ToProblem(result);
        })
      .WithName("ObterLeituraDiaDesafioBiblia")
      .WithSummary("Obtém em lote os capítulos e textos integrais de um dia do desafio")
      .WithDescription("Retorna todos os capítulos e versículos atribuídos ao dia informado junto ao estado de conclusão de cada capítulo.")
      .Produces<BibleDayReadingResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    desafio.MapPut(
        "/capitulos/{canonicalIndex:int}",
        async (
          int canonicalIndex,
          SetChapterCompletionRequest body,
          HttpContext httpContext,
          SetChapterCompletionCommand command,
          CancellationToken ct) =>
        {
          var userId = BibleHttpUser.TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          var result = await command.ExecuteAsync(
            userId.Value,
            canonicalIndex,
            body.IsCompleted,
            body.CompletedOnDate,
            ct);

          return result.IsSuccess
            ? Results.Ok(ChapterCompletionUpdateResponse.FromDto(result.Value))
            : ToProblem(result);
        })
      .WithName("DefinirConclusaoCapituloBiblia")
      .WithSummary("Marca ou desmarca a conclusão de um capítulo canônico no ciclo ativo")
      .WithDescription("Operação idempotente por capítulo (1 a 1.301). Conclui automaticamente o ciclo ao atingir 1.301 capítulos concluídos.")
      .Produces<ChapterCompletionUpdateResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    desafio.MapPost(
        "/dias/{dayNumber:int}/concluir",
        async (
          int dayNumber,
          CompleteChallengeDayRequest? body,
          HttpContext httpContext,
          CompleteChallengeDayCommand command,
          CancellationToken ct) =>
        {
          var userId = BibleHttpUser.TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          var result = await command.ExecuteAsync(
            userId.Value,
            dayNumber,
            body?.CompletedOnDate,
            ct);

          return result.IsSuccess
            ? Results.Ok(CompleteChallengeDayResponse.FromDto(result.Value))
            : ToProblem(result);
        })
      .WithName("ConcluirDiaDesafioBiblia")
      .WithSummary("Conclui em lote todos os capítulos pendentes de um dia do desafio")
      .WithDescription("Atalho transacional e idempotente para marcar como concluídos todos os capítulos pendentes do dia especificado.")
      .Produces<CompleteChallengeDayResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    desafio.MapPost(
        "/recalcular",
        async (
          RecalculateBibleChallengePaceRequest? body,
          HttpContext httpContext,
          RecalculateBibleChallengePaceCommand command,
          CancellationToken ct) =>
        {
          var userId = BibleHttpUser.TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          var result = await command.ExecuteAsync(
            userId.Value,
            body?.NewTargetEndDate,
            body?.ReferenceDate,
            body?.PreviewOnly ?? false,
            ct);

          return result.IsSuccess
            ? Results.Ok(RecalculatePaceResponse.FromDto(result.Value))
            : ToProblem(result);
        })
      .WithName("RecalcularRitmoDesafioBiblia")
      .WithSummary("Pré-visualiza ou aplica o recálculo de ritmo por compressão")
      .WithDescription("Redistribui os capítulos pendentes em ordem canônica pelos dias restantes. Retorna erro 400 (BibleChallenge.DeadlineExpired) se o prazo já venceu e nenhuma nova data final foi informada.")
      .Produces<RecalculatePaceResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    desafio.MapGet(
        "/ciclos",
        async (
          HttpContext httpContext,
          ListBibleChallengeCyclesQuery query,
          CancellationToken ct) =>
        {
          var userId = BibleHttpUser.TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          var result = await query.ExecuteAsync(userId.Value, ct);
          return result.IsSuccess
            ? Results.Ok(
              new BibleChallengeCyclesResponse(
                result.Value.Select(BibleChallengeCycleSummaryResponse.FromDto).ToArray()))
            : ToProblem(result);
        })
      .WithName("ListarCiclosDesafioBiblia")
      .WithSummary("Lista o histórico de ciclos concluídos e arquivados da conta")
      .WithDescription("Retorna os ciclos anteriores ordenados do mais recente para o mais antigo, preservando conquistas e histórico.")
      .Produces<BibleChallengeCyclesResponse>(StatusCodes.Status200OK)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    biblia.MapGet(
        "/capitulos/{canonicalIndex:int}",
        async (
          int canonicalIndex,
          HttpContext httpContext,
          GetBibleChapterTextQuery query,
          CancellationToken ct) =>
        {
          var userId = BibleHttpUser.TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          var result = await query.ExecuteByCanonicalIndexAsync(canonicalIndex, ct);
          if (result.IsFailure)
          {
            return ToProblem(result);
          }

          var dto = result.Value;
          var etag = BibleHttpCache.BuildETag(dto.ContentHash);

          httpContext.Response.Headers.CacheControl = BibleHttpCache.ChapterCacheControl;
          httpContext.Response.Headers.ETag = etag;

          if (BibleHttpCache.MatchesIfNoneMatch(httpContext.Request.Headers.IfNoneMatch, etag))
          {
            return Results.StatusCode(StatusCodes.Status304NotModified);
          }

          return Results.Ok(BibleChapterTextResponse.FromDto(dto));
        })
      .WithName("ObterCapituloBiblia")
      .WithSummary("Obtém o texto integral imutável de um capítulo bíblico canônico")
      .WithDescription("Retorna metadados e versículos do capítulo (1 a 1.301) com cache HTTP privado de 24 horas e validação condicional via ETag (ContentHash).")
      .Produces<BibleChapterTextResponse>(StatusCodes.Status200OK)
      .Produces(StatusCodes.Status304NotModified)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status404NotFound)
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
