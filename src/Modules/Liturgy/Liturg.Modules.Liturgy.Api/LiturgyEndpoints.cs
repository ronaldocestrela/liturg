using Liturg.Modules.Liturgy.Application;
using Liturg.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;

namespace Liturg.Modules.Liturgy.Api;

/// <summary>
/// Endpoints Minimal API do módulo Liturgy.
/// </summary>
public static class LiturgyEndpoints
{
  /// <summary>
  /// Registra o GET da liturgia por data.
  /// </summary>
  public static IEndpointRouteBuilder MapLiturgyEndpoints(this IEndpointRouteBuilder endpoints)
  {
    endpoints.MapGet(
        "/liturgia/{data}",
        async Task<IResult> (
          string data,
          string? atualizar,
          GetLiturgyByDate useCase,
          HttpContext http,
          CancellationToken cancellationToken) =>
        {
          var dateResult = LiturgyDateParser.Parse(data);
          if (dateResult.IsFailure)
          {
            return ToProblem(dateResult);
          }

          var refreshResult = LiturgyDateParser.ParseForceRefresh(atualizar);
          if (refreshResult.IsFailure)
          {
            return ToProblem(refreshResult);
          }

          var liturgy = await useCase.ExecuteAsync(
            dateResult.Value,
            refreshResult.Value,
            cancellationToken);

          http.Response.Headers.CacheControl = LiturgyHttpCache.ResolveCacheControl(
            refreshResult.Value,
            liturgy.Origin);

          return Results.Ok(LiturgyDayResponseMapping.FromDomain(liturgy));
        })
      .WithName("ObterLiturgiaPorData")
      .WithSummary("Obtém a liturgia de uma data")
      .WithDescription(
        "Consulta a API CNBB com timeout curto e usa o catálogo embutido em falha. " +
        "O campo origin indica AoVivo ou CatalogoOffline. " +
        "Cache HTTP: public, max-age=300 quando origin é AoVivo e atualizar não é true; " +
        "no-store quando atualizar=true ou origin é CatalogoOffline.")
      .Produces<LiturgyDayResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .RequireRateLimiting("anonimo");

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