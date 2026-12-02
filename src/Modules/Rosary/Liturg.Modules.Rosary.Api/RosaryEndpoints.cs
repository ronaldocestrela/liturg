using Liturg.Modules.Rosary.Application;
using Liturg.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;

namespace Liturg.Modules.Rosary.Api;

/// <summary>
/// Endpoints Minimal API do módulo Rosary.
/// </summary>
public static class RosaryEndpoints
{
  /// <summary>
  /// Registra os GET de mistérios e roteiro.
  /// </summary>
  public static IEndpointRouteBuilder MapRosaryEndpoints(this IEndpointRouteBuilder endpoints)
  {
    endpoints.MapGet(
        "/tercos/misterios/{data}",
        (string data, GetMysteriesByDate useCase) =>
        {
          var dateResult = RosaryQueryParser.ParseRequiredDate(data);
          if (dateResult.IsFailure)
          {
            return ToProblem(dateResult);
          }

          return Results.Ok(useCase.Execute(dateResult.Value));
        })
      .WithName("ObterMisteriosDoDia")
      .WithSummary("Obtém os mistérios do Santo Terço para uma data")
      .WithDescription("Determina o conjunto pelo dia da semana e devolve os cinco mistérios com metadados.")
      .Produces<MysteryDayResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .RequireRateLimiting("anonimo");

    endpoints.MapGet(
        "/tercos/{tipo}/roteiro",
        (string tipo, string? data, string? conjunto, GetRosaryScript useCase) =>
        {
          var typeResult = RosaryQueryParser.ParseRosaryType(tipo);
          if (typeResult.IsFailure)
          {
            return ToProblem(typeResult);
          }

          var dateResult = RosaryQueryParser.ParseOptionalDate(data);
          if (dateResult.IsFailure)
          {
            return ToProblem(dateResult);
          }

          var setResult = RosaryQueryParser.ParseOptionalMysterySet(conjunto);
          if (setResult.IsFailure)
          {
            return ToProblem(setResult);
          }

          var scriptResult = useCase.Execute(typeResult.Value, dateResult.Value, setResult.Value);
          if (scriptResult.IsFailure)
          {
            return ToProblem(scriptResult);
          }

          return Results.Ok(scriptResult.Value);
        })
      .WithName("ObterRoteiroDoTerco")
      .WithSummary("Obtém o roteiro guiado de um terço")
      .WithDescription(
        "Para o Santo Terço, informe data ou conjunto. Misericórdia e São José exigem data e rejeitam conjunto.")
      .Produces<RosaryScriptResponse>(StatusCodes.Status200OK)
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