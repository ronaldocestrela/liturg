using System.Globalization;
using System.Security.Claims;
using Liturg.Modules.Audio.Application.Queries;
using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;

namespace Liturg.Modules.Audio.Api;

/// <summary>
/// Mapeamento das Minimal APIs do módulo <c>Audio</c> sob o prefixo <c>/api/v1/audio</c> (ADR-0055 e ADR-0056).
/// </summary>
public static class AudioEndpoints
{
  /// <summary>
  /// Registra as rotas HTTP públicas (amostra gratuita) e pagas (assinantes ativos) do módulo <c>Audio</c>.
  /// </summary>
  /// <param name="endpoints">Construtor de rotas da aplicação.</param>
  /// <returns>O próprio <see cref="IEndpointRouteBuilder"/> para encadeamento.</returns>
  public static IEndpointRouteBuilder MapAudioEndpoints(this IEndpointRouteBuilder endpoints)
  {
    ArgumentNullException.ThrowIfNull(endpoints);

    var audioRoot = endpoints
      .MapGroup("/api/v1/audio")
      .WithTags("Áudio");

    // Amostra fixa gratuita (~15s) para conversão no paywall (sem exigir autenticação/assinatura).
    audioRoot.MapGet(
        "/amostra",
        async (
          HttpContext httpContext,
          GetFreeVoiceSampleQuery query,
          CancellationToken ct) =>
        {
          var result = await query.ExecuteAsync(ct);
          if (result.IsFailure)
          {
            return ToProblem(result);
          }

          httpContext.Response.Headers.CacheControl = "public, max-age=3600";
          return Results.Ok(FreeVoiceSampleResponse.FromDto(result.Value));
        })
      .AllowAnonymous()
      .RequireRateLimiting("anonimo")
      .WithName("ObterAmostraAudioGratuita")
      .WithSummary("Obtém a amostra gratuita (~15s) da narração em áudio do LITURG")
      .WithDescription("Retorna metadados e Presigned URL da amostra fixa pré-gravada utilizada para conversão no paywall. Não exige autenticação nem assinatura.")
      .Produces<FreeVoiceSampleResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status429TooManyRequests)
      .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    // Rotas exclusivas para assinantes ativos com Presigned URLs curtas e Cache-Control: no-store.
    var paid = audioRoot
      .MapGroup("")
      .RequireAuthorization(SubscriptionPolicies.RequireActiveSubscription)
      .RequireRateLimiting("autenticado")
      .AddEndpointFilter(ApplyNoStoreHeaderAsync);

    paid.MapGet(
        "/liturgia/{data}",
        async (
          string data,
          HttpContext httpContext,
          GetLiturgyWordAudioPlaylistQuery query,
          CancellationToken ct) =>
        {
          var userId = TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          if (!DateOnly.TryParseExact(data, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
          {
            return ToProblem(Result.Failure(AudioErrors.InvalidLiturgyDate));
          }

          var result = await query.ExecuteAsync(parsedDate, userId.Value, TtsTriggerSource.OnDemand, false, ct);
          return result.IsSuccess
            ? Results.Ok(LiturgyWordAudioPlaylistResponse.FromDto(result.Value))
            : ToProblem(result);
        })
      .WithName("ObterAudioLiturgiaPalavra")
      .WithSummary("Obtém a playlist de áudio da Liturgia da Palavra para uma data")
      .WithDescription("Exclusivo para assinantes ativos. Retorna Presigned URLs curtas (15 min) para Primeira Leitura, Salmo Responsorial, Segunda Leitura (quando houver) e Evangelho.")
      .Produces<LiturgyWordAudioPlaylistResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status429TooManyRequests)
      .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    paid.MapGet(
        "/biblia/capitulos/{canonicalIndex:int}",
        async (
          int canonicalIndex,
          HttpContext httpContext,
          GetBibleChapterAudioQuery query,
          CancellationToken ct) =>
        {
          var userId = TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          var result = await query.ExecuteAsync(canonicalIndex, userId.Value, TtsTriggerSource.OnDemand, ct);
          return result.IsSuccess
            ? Results.Ok(AudioTrackResponse.FromDto(result.Value))
            : ToProblem(result);
        })
      .WithName("ObterAudioCapituloBiblia")
      .WithSummary("Obtém ou gera sob demanda o áudio de um capítulo canônico da Bíblia")
      .WithDescription("Exclusivo para assinantes ativos. Executa fluxo cache-first com lock single-flight e guardrails de custo em cache miss.")
      .Produces<AudioTrackResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status429TooManyRequests)
      .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    paid.MapGet(
        "/biblia/dias/{dayNumber:int}",
        async (
          int dayNumber,
          HttpContext httpContext,
          GetBibleDayAudioPlaylistQuery query,
          CancellationToken ct) =>
        {
          var userId = TryGetUserId(httpContext.User);
          if (userId is null)
          {
            return Results.Unauthorized();
          }

          var result = await query.ExecuteAsync(userId.Value, dayNumber, ct);
          return result.IsSuccess
            ? Results.Ok(BibleDayAudioPlaylistResponse.FromDto(result.Value))
            : ToProblem(result);
        })
      .WithName("ObterAudioDiaDesafioBiblia")
      .WithSummary("Obtém a playlist de áudio dos capítulos de um dia do Desafio Bíblico ativo")
      .WithDescription("Exclusivo para assinantes ativos. Resolve os capítulos do dia no ciclo ativo do usuário em ordem canônica com Presigned URLs curtas.")
      .Produces<BibleDayAudioPlaylistResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status429TooManyRequests)
      .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    AudioBackofficeEndpoints.MapBackofficeAudioEndpoints(endpoints);

    return endpoints;
  }

  private static ValueTask<object?> ApplyNoStoreHeaderAsync(
    EndpointFilterInvocationContext context,
    EndpointFilterDelegate next)
  {
    context.HttpContext.Response.Headers.CacheControl = "no-store";
    return next(context);
  }

  internal static Guid? TryGetUserId(ClaimsPrincipal user)
  {
    var subject = user.FindFirstValue(ClaimTypes.NameIdentifier)
      ?? user.FindFirstValue("sub");
    return Guid.TryParse(subject, out var id) && id != Guid.Empty ? id : null;
  }

  internal static IResult ToProblem(Result result)
  {
    var status = ResolveHttpStatus(result.Error);
    return Results.Problem(
      title: result.Error.Message,
      statusCode: status,
      extensions: new Dictionary<string, object?>
      {
        ["code"] = result.Error.Code,
        ["errorType"] = result.Error.ErrorType.ToString()
      });
  }

  internal static IResult ToProblem<T>(Result<T> result) => ToProblem(Result.Failure(result.Error));

  private static int ResolveHttpStatus(Error error)
  {
    if (error.Code == AudioErrors.MonthlyBudgetExceeded.Code
      || error.Code == AudioErrors.LiturgyLiveUnavailable.Code
      || error.Code == AudioErrors.ProviderNotConfigured.Code
      || error.Code == AudioErrors.StorageNotConfigured.Code)
    {
      return StatusCodes.Status503ServiceUnavailable;
    }

    return ErrorHttpStatus.From(error.ErrorType);
  }
}
