using Liturg.Modules.Prayers.Application;
using Liturg.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;

namespace Liturg.Modules.Prayers.Api;

/// <summary>
/// Endpoints Minimal API do módulo Prayers.
/// </summary>
public static class PrayersEndpoints
{
  /// <summary>
  /// Registra os GET de lista e detalhe.
  /// </summary>
  public static IEndpointRouteBuilder MapPrayersEndpoints(this IEndpointRouteBuilder endpoints)
  {
    endpoints.MapGet(
        "/oracoes",
        (string? categoria, string? busca, ListPrayers useCase) =>
        {
          var categoryResult = PrayerQueryParser.ParseOptionalCategory(categoria);
          if (categoryResult.IsFailure)
          {
            return ToProblem(categoryResult);
          }

          var prayers = useCase.Execute(categoryResult.Value, busca);
          return Results.Ok(PrayerResponseMapping.FromDomain(prayers));
        })
      .WithName("ListarOracoes")
      .WithSummary("Lista orações tradicionais do catálogo")
      .WithDescription(
        "Filtra por categoria e busca em título, subtítulo e texto. Sem filtros, devolve as 16 orações.")
      .Produces<PrayerListResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .RequireRateLimiting("anonimo");

    endpoints.MapGet(
        "/oracoes/{id}",
        (string id, GetPrayerById useCase) =>
        {
          var result = useCase.Execute(id);
          if (result.IsFailure)
          {
            return ToProblem(result);
          }

          return Results.Ok(PrayerResponseMapping.FromDomain(result.Value));
        })
      .WithName("ObterOracaoPorId")
      .WithSummary("Obtém uma oração pelo identificador")
      .WithDescription("Ids estáveis como pai_nosso e salve_rainha.")
      .Produces<PrayerResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status404NotFound)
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