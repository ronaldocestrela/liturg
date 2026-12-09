using System.Net;
using System.Text.Json;
using Liturg.SharedKernel;

namespace Liturg.Backoffice.Services;

/// <summary>
/// Converte respostas HTTP de erro (<c>ProblemDetails</c> ou payload genérico) em <see cref="Error"/> tipado.
/// </summary>
public static class BackofficeProblemDetailsParser
{
  /// <summary>
  /// Lê o corpo de uma resposta HTTP sem sucesso e produz um <see cref="Error"/> padronizado.
  /// </summary>
  /// <param name="response">Resposta HTTP com status de erro.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Instância de <see cref="Error"/> correspondente ao erro retornado pela API.</returns>
  public static async Task<Error> ParseAsync(HttpResponseMessage response, CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(response);

    string? body = null;
    try
    {
      body = await response.Content.ReadAsStringAsync(ct);
    }
    catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
    {
      body = null;
    }

    return Parse(response.StatusCode, body);
  }

  /// <summary>
  /// Interpreta um status HTTP e o corpo textual opcional de <c>ProblemDetails</c> em <see cref="Error"/>.
  /// </summary>
  /// <param name="statusCode">Código de status HTTP recebido.</param>
  /// <param name="responseBody">Corpo JSON opcional no formato RFC 7807 / ProblemDetails.</param>
  /// <returns>Instância de <see cref="Error"/> com código, mensagem e <see cref="ErrorType"/> semânticos.</returns>
  public static Error Parse(HttpStatusCode statusCode, string? responseBody)
  {
    var fallbackType = MapStatusCode(statusCode);
    var fallbackCode = $"Backoffice.Http.{(int)statusCode}";
    var fallbackMessage = DefaultMessageFor(statusCode);

    if (string.IsNullOrWhiteSpace(responseBody))
    {
      return new Error(fallbackCode, fallbackMessage, fallbackType);
    }

    try
    {
      using var doc = JsonDocument.Parse(responseBody);
      if (doc.RootElement.ValueKind != JsonValueKind.Object)
      {
        return new Error(fallbackCode, fallbackMessage, fallbackType);
      }

      var root = doc.RootElement;
      var code = ReadString(root, "code") ?? fallbackCode;
      var detail = ReadString(root, "detail");
      var title = ReadString(root, "title");
      var message = !string.IsNullOrWhiteSpace(detail)
        ? detail!
        : !string.IsNullOrWhiteSpace(title)
          ? title!
          : fallbackMessage;

      var parsedType = TryParseErrorType(ReadString(root, "errorType")) ?? fallbackType;
      return new Error(code, message, parsedType);
    }
    catch (JsonException)
    {
      return new Error(fallbackCode, fallbackMessage, fallbackType);
    }
  }

  private static string? ReadString(JsonElement root, string propertyName)
  {
    foreach (var prop in root.EnumerateObject())
    {
      if (string.Equals(prop.Name, propertyName, StringComparison.OrdinalIgnoreCase)
          && prop.Value.ValueKind == JsonValueKind.String)
      {
        return prop.Value.GetString();
      }
    }

    return null;
  }

  private static ErrorType? TryParseErrorType(string? raw)
  {
    if (string.IsNullOrWhiteSpace(raw))
    {
      return null;
    }

    return Enum.TryParse<ErrorType>(raw, ignoreCase: true, out var parsed) ? parsed : null;
  }

  private static ErrorType MapStatusCode(HttpStatusCode statusCode) =>
    statusCode switch
    {
      HttpStatusCode.BadRequest => ErrorType.Validation,
      HttpStatusCode.UnprocessableEntity => ErrorType.Validation,
      HttpStatusCode.Unauthorized => ErrorType.Unauthorized,
      HttpStatusCode.Forbidden => ErrorType.Forbidden,
      HttpStatusCode.NotFound => ErrorType.NotFound,
      HttpStatusCode.Conflict => ErrorType.Conflict,
      HttpStatusCode.TooManyRequests => ErrorType.RateLimit,
      _ => ErrorType.ExternalFailure
    };

  private static string DefaultMessageFor(HttpStatusCode statusCode) =>
    statusCode switch
    {
      HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity => "Os dados enviados são inválidos.",
      HttpStatusCode.Unauthorized => "Sessão expirada ou credenciais inválidas.",
      HttpStatusCode.Forbidden => "Você não possui permissão para executar esta operação.",
      HttpStatusCode.NotFound => "O registro solicitado não foi encontrado.",
      HttpStatusCode.Conflict => "A operação entrou em conflito com o estado atual do recurso.",
      HttpStatusCode.TooManyRequests => "Limite de requisições excedido. Aguarde alguns instantes e tente novamente.",
      _ => $"Falha na comunicação com a API administrativa (HTTP {(int)statusCode})."
    };
}
