using System.Net;
using System.Text.Json;
using Liturg.Modules.Liturgy.Application;
using Liturg.SharedKernel;

namespace Liturg.Modules.Liturgy.Infrastructure;

/// <summary>
/// Cliente HTTP tipado da API pública Liturgia Diária.
/// </summary>
public sealed class LiturgyApiClient : ILiveLiturgyGateway
{
  private static readonly JsonSerializerOptions JsonOptions = new()
  {
    PropertyNameCaseInsensitive = true
  };

  private readonly HttpClient _httpClient;

  /// <summary>
  /// Cria o cliente com <see cref="HttpClient"/> configurado pelo host.
  /// </summary>
  public LiturgyApiClient(HttpClient httpClient) => _httpClient = httpClient;

  /// <inheritdoc />
  public async Task<Result<LiveLiturgyPayload>> FetchAsync(DateOnly date, CancellationToken cancellationToken)
  {
    try
    {
      var path =
        $"v2/?dia={date.Day}&mes={date.Month}&ano={date.Year}";

      using var response = await _httpClient.GetAsync(path, cancellationToken);
      if (response.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout)
      {
        return ExternalFailure("liturgy.timeout", "A consulta à liturgia diária expirou.");
      }

      if (!response.IsSuccessStatusCode)
      {
        return ExternalFailure(
          "liturgy.http_error",
          $"A API pública respondeu com status {(int)response.StatusCode}.");
      }

      await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
      var dto = await JsonSerializer.DeserializeAsync<LiturgyApiResponseDto>(stream, JsonOptions, cancellationToken);
      if (dto is null)
      {
        return ExternalFailure("liturgy.invalid_body", "O corpo da resposta da API é inválido.");
      }

      return Result.Success(LiturgyApiMapper.ToPayload(dto));
    }
    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
    {
      throw;
    }
    catch (TaskCanceledException)
    {
      return ExternalFailure("liturgy.timeout", "A consulta à liturgia diária expirou.");
    }
    catch (HttpRequestException ex)
    {
      return ExternalFailure("liturgy.network", ex.Message);
    }
    catch (JsonException)
    {
      return ExternalFailure("liturgy.invalid_json", "Não foi possível interpretar o JSON da API.");
    }
  }

  private static Result<LiveLiturgyPayload> ExternalFailure(string code, string message) =>
    Result.Failure<LiveLiturgyPayload>(new Error(code, message, ErrorType.ExternalFailure));
}