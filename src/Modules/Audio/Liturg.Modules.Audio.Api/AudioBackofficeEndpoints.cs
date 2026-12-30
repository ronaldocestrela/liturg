using System.Globalization;
using Liturg.Modules.Audio.Application.Commands;
using Liturg.Modules.Audio.Application.Queries;
using Liturg.Modules.Audio.Domain;
using Liturg.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Liturg.Modules.Audio.Api;

/// <summary>
/// Endpoints administrativos do módulo <c>Audio</c> sob <c>/api/v1/backoffice/audio</c>,
/// protegidos pelo esquema <c>BackofficeBearer</c>, políticas RBAC, CORS e rate limiting do Backoffice (Fase 5).
/// </summary>
internal static class AudioBackofficeEndpoints
{
  // Constantes equivalentes às políticas registradas pelo Liturg.ApiHost para o Backoffice (sem acoplar Audio -> Backoffice).
  private const string BackofficeCorsPolicy = "LiturgBackoffice";
  private const string BackofficeRateLimitPolicy = "backoffice";
  private const string BackofficeReadPolicy = "BackofficeRead";
  private const string BackofficeSupportPolicy = "BackofficeSupport";

  /// <summary>
  /// Mapeia as rotas operacionais de monitoramento e gestão de Áudio TTS para o Backoffice.
  /// </summary>
  /// <param name="endpoints">Construtor de rotas da aplicação.</param>
  public static void MapBackofficeAudioEndpoints(IEndpointRouteBuilder endpoints)
  {
    var backofficeAudio = endpoints
      .MapGroup("/api/v1/backoffice/audio")
      .WithTags("Backoffice Áudio TTS")
      .RequireCors(BackofficeCorsPolicy)
      .RequireRateLimiting(BackofficeRateLimitPolicy)
      .AddEndpointFilter(ApplyNoStoreHeadersAsync);

    backofficeAudio.MapGet(
        "/metricas",
        async (
          GetAudioBackofficeMetricsQuery query,
          CancellationToken ct) =>
        {
          var result = await query.ExecuteAsync(recentLimit: 20, cancellationToken: ct);
          return result.IsSuccess
            ? Results.Ok(AudioBackofficeMetricsResponse.FromDto(result.Value))
            : AudioEndpoints.ToProblem(result);
        })
      .RequireAuthorization(BackofficeReadPolicy)
      .WithName("BackofficeAudioMetricas")
      .WithSummary("Obtém métricas consolidadas de cache, custos ElevenLabs e pré-geração diária de áudio")
      .WithDescription("Retorna totais de faixas cacheadas (Liturgia vs. Bíblia), caracteres sintetizados no mês, custo estimado, taxa de cache hit e status da pré-geração do dia.")
      .Produces<AudioBackofficeMetricsResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    backofficeAudio.MapPost(
        "/regerar",
        async (
          RegenerateAudioTrackRequest body,
          HttpContext httpContext,
          RegenerateAudioTrackCommand command,
          CancellationToken ct) =>
        {
          var operatorId = AudioEndpoints.TryGetUserId(httpContext.User);
          var result = await command.ExecuteAsync(
            body.ResourceKey,
            operatorId,
            body.ForceRefreshLiturgy,
            ct);

          return result.IsSuccess
            ? Results.Ok(AudioTrackResponse.FromDto(result.Value))
            : AudioEndpoints.ToProblem(result);
        })
      .RequireAuthorization(BackofficeSupportPolicy)
      .WithName("BackofficeAudioRegerarFaixa")
      .WithSummary("Invalida o cache e re-gera uma faixa específica de áudio (Liturgia ou Bíblia)")
      .WithDescription("Restrito a operadores Support e Admin. Remove eventual objeto anterior no MinIO e sintetiza novamente a faixa informada em ResourceKey.")
      .Produces<AudioTrackResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status409Conflict)
      .ProducesProblem(StatusCodes.Status429TooManyRequests)
      .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    backofficeAudio.MapPost(
        "/prewarm-liturgia",
        async (
          PrewarmLiturgyAudioRequest? body,
          GetAudioBackofficeMetricsQuery metricsQuery,
          PrewarmLiturgyWordAudioCommand command,
          CancellationToken ct) =>
        {
          DateOnly targetDate;
          if (string.IsNullOrWhiteSpace(body?.Date))
          {
            targetDate = metricsQuery.GetCurrentBrasiliaDate();
          }
          else if (!DateOnly.TryParseExact(body.Date.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out targetDate))
          {
            return AudioEndpoints.ToProblem(Result.Failure(AudioErrors.InvalidLiturgyDate));
          }

          var result = await command.ExecuteAsync([targetDate], ct);
          if (result.IsFailure)
          {
            return AudioEndpoints.ToProblem(result);
          }

          var dateKey = targetDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
          return Results.Ok(AudioPrewarmReportResponse.FromDto(dateKey, result.Value));
        })
      .RequireAuthorization(BackofficeSupportPolicy)
      .WithName("BackofficeAudioPrewarmLiturgia")
      .WithSummary("Dispara manualmente a pré-geração da Liturgia da Palavra para uma data")
      .WithDescription("Restrito a operadores Support e Admin. Executa o fluxo idempotente de pré-aquecimento da Liturgia da Palavra para a data informada (ou hoje em Brasília).")
      .Produces<AudioPrewarmReportResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status429TooManyRequests)
      .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
  }

  private static ValueTask<object?> ApplyNoStoreHeadersAsync(
    EndpointFilterInvocationContext context,
    EndpointFilterDelegate next)
  {
    context.HttpContext.Response.Headers.CacheControl = "no-store";
    context.HttpContext.Response.Headers.Pragma = "no-cache";
    return next(context);
  }
}
