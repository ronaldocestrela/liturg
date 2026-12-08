using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using System.Text.Json;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Liturg.SharedKernel;
using Microsoft.Extensions.Configuration;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Cliente HTTP e SSE para o módulo <c>Assistant</c> (<c>/api/v1/assistant/sessions/**</c>, ADR-0035).
/// </summary>
public sealed class AssistantApiClient
{
  private static readonly TimeSpan StandardTimeout = TimeSpan.FromSeconds(15);
  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  private readonly HttpClient _http;
  private readonly Uri _baseUri;
  private readonly IAccountSessionStore _session;
  private readonly IAssistantStreamRequestConfigurator _streamConfigurator;

  /// <summary>
  /// Cria o cliente HTTP/SSE do Assistente utilizando um <see cref="AssistantStreamHttpClient"/> dedicado.
  /// </summary>
  /// <param name="streamHttpClient">Wrapper de <see cref="HttpClient"/> com timeout compatível com SSE.</param>
  /// <param name="configuration">Configuração contendo <c>Api:BaseUrl</c>.</param>
  /// <param name="session">Armazenamento da sessão autenticada para envio do token Bearer.</param>
  /// <param name="streamConfigurator">Configurador opcional de transporte por plataforma (WASM/MAUI).</param>
  public AssistantApiClient(
    AssistantStreamHttpClient streamHttpClient,
    IConfiguration configuration,
    IAccountSessionStore session,
    IAssistantStreamRequestConfigurator streamConfigurator)
  {
    ArgumentNullException.ThrowIfNull(streamHttpClient);
    ArgumentNullException.ThrowIfNull(configuration);
    ArgumentNullException.ThrowIfNull(session);
    ArgumentNullException.ThrowIfNull(streamConfigurator);

    var baseUrl = configuration["Api:BaseUrl"]
      ?? throw new InvalidOperationException("Api:BaseUrl não configurada.");
    _http = streamHttpClient.Client;
    _baseUri = new Uri(baseUrl.TrimEnd('/') + "/");
    _session = session;
    _streamConfigurator = streamConfigurator;
  }

  /// <summary>
  /// Lista as sessões conversacionais do assinante autenticado (<c>GET /api/v1/assistant/sessions</c>).
  /// </summary>
  /// <param name="limit">Quantidade máxima opcional de sessões.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Lista ordenada de sessões em <see cref="Result{T}"/>.</returns>
  public async Task<Result<IReadOnlyList<ChatSessionSummaryJson>>> ListSessionsAsync(int? limit, CancellationToken ct)
  {
    var relative = limit.HasValue
      ? $"api/v1/assistant/sessions?limit={limit.Value}"
      : "api/v1/assistant/sessions";

    using var request = CreateAuthenticatedRequest(HttpMethod.Get, relative);
    return await SendJsonAsync<IReadOnlyList<ChatSessionSummaryJson>>(
      request,
      "Não foi possível carregar o histórico de conversas.",
      ct);
  }

  /// <summary>
  /// Cria uma nova sessão conversacional (<c>POST /api/v1/assistant/sessions</c>).
  /// </summary>
  /// <param name="title">Título inicial opcional.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Resumo da sessão criada em <see cref="Result{T}"/>.</returns>
  public async Task<Result<ChatSessionSummaryJson>> CreateSessionAsync(string? title, CancellationToken ct)
  {
    using var request = CreateAuthenticatedRequest(HttpMethod.Post, "api/v1/assistant/sessions");
    request.Content = JsonContent.Create(new CreateChatSessionRequestJson(title), options: JsonOptions);
    return await SendJsonAsync<ChatSessionSummaryJson>(
      request,
      "Não foi possível iniciar uma nova conversa.",
      ct);
  }

  /// <summary>
  /// Obtém o histórico completo de mensagens e citações de uma sessão (<c>GET /api/v1/assistant/sessions/{id}</c>).
  /// </summary>
  /// <param name="sessionId">Identificador da sessão.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Detalhes da sessão em <see cref="Result{T}"/>.</returns>
  public async Task<Result<ChatSessionDetailJson>> GetSessionAsync(Guid sessionId, CancellationToken ct)
  {
    using var request = CreateAuthenticatedRequest(HttpMethod.Get, $"api/v1/assistant/sessions/{sessionId}");
    return await SendJsonAsync<ChatSessionDetailJson>(
      request,
      "Não foi possível carregar esta conversa.",
      ct);
  }

  /// <summary>
  /// Exclui uma sessão conversacional e suas mensagens (<c>DELETE /api/v1/assistant/sessions/{id}</c>).
  /// </summary>
  /// <param name="sessionId">Identificador da sessão.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result"/> indicando sucesso ou falha previsível.</returns>
  public async Task<Result> DeleteSessionAsync(Guid sessionId, CancellationToken ct)
  {
    using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
    timeoutCts.CancelAfter(StandardTimeout);
    using var request = CreateAuthenticatedRequest(HttpMethod.Delete, $"api/v1/assistant/sessions/{sessionId}");

    HttpResponseMessage response;
    try
    {
      response = await _http.SendAsync(request, timeoutCts.Token);
    }
    catch (OperationCanceledException) when (ct.IsCancellationRequested)
    {
      return Result.Failure(new Error("assistant.cancelled", "Operação cancelada.", ErrorType.Validation));
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
    {
      return Result.Failure(CreateOfflineError());
    }

    using (response)
    {
      if (response.IsSuccessStatusCode)
      {
        return Result.Success();
      }

      var error = await MapHttpFailureAsync(response, "Não foi possível excluir a conversa.", ct);
      return Result.Failure(error);
    }
  }

  /// <summary>
  /// Envia uma pergunta e consome os eventos SSE (<c>delta</c>, <c>citations</c>, <c>completed</c>, <c>error</c>)
  /// de forma progressiva (ADR-0035).
  /// </summary>
  /// <param name="sessionId">Identificador da sessão ativa.</param>
  /// <param name="content">Pergunta enviada pelo usuário.</param>
  /// <param name="onEvent">Callback assíncrono invocado a cada evento SSE recebido.</param>
  /// <param name="ct">Token de cancelamento cooperativo.</param>
  /// <returns>Um <see cref="Result"/> indicando conclusão do stream ou falha previsível.</returns>
  public async Task<Result> StreamMessageAsync(
    Guid sessionId,
    string content,
    Func<AssistantStreamChunk, Task> onEvent,
    CancellationToken ct)
  {
    ArgumentNullException.ThrowIfNull(onEvent);

    if (string.IsNullOrWhiteSpace(content))
    {
      return Result.Failure(new Error(
        "assistant.validation",
        "Digite uma pergunta antes de enviar.",
        ErrorType.Validation));
    }

    using var request = CreateAuthenticatedRequest(HttpMethod.Post, $"api/v1/assistant/sessions/{sessionId}/messages/stream");
    request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
    request.Content = JsonContent.Create(new SendMessageRequestJson(content.Trim()), options: JsonOptions);
    _streamConfigurator.Configure(request);

    HttpResponseMessage response;
    try
    {
      response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
    }
    catch (OperationCanceledException) when (ct.IsCancellationRequested)
    {
      return Result.Failure(new Error(
        "assistant.cancelled",
        "Geração interrompida.",
        ErrorType.Validation));
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
    {
      return Result.Failure(CreateOfflineError());
    }

    using (response)
    {
      if (!response.IsSuccessStatusCode)
      {
        var error = await MapHttpFailureAsync(response, "Não foi possível enviar sua pergunta no momento.", ct);
        return Result.Failure(error);
      }

      try
      {
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        var parser = SseParser.Create(stream);

        await foreach (var sseItem in parser.EnumerateAsync(ct))
        {
          var chunk = ParseSseItem(sseItem);
          if (chunk is not null)
          {
            await onEvent(chunk);
          }
        }

        return Result.Success();
      }
      catch (OperationCanceledException) when (ct.IsCancellationRequested)
      {
        return Result.Failure(new Error(
          "assistant.cancelled",
          "Geração interrompida.",
          ErrorType.Validation));
      }
      catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException)
      {
        return Result.Failure(CreateOfflineError());
      }
    }
  }

  private static AssistantStreamChunk? ParseSseItem(SseItem<string> item)
  {
    var eventType = item.EventType?.Trim().ToLowerInvariant();
    if (string.IsNullOrWhiteSpace(item.Data))
    {
      return null;
    }

    return eventType switch
    {
      "delta" => Deserialize<AssistantDeltaEventJson>(item.Data) is { } delta
        ? new AssistantStreamChunk(AssistantStreamChunkKind.Delta, DeltaText: delta.Text)
        : null,
      "citations" => Deserialize<AssistantCitationsEventJson>(item.Data) is { } citations
        ? new AssistantStreamChunk(AssistantStreamChunkKind.Citations, Citations: citations.Citations)
        : null,
      "completed" => Deserialize<AssistantCompletedEventJson>(item.Data) is { } completed
        ? new AssistantStreamChunk(
            AssistantStreamChunkKind.Completed,
            MessageId: completed.MessageId,
            TokensUsed: completed.TokensUsed,
            SessionTitle: completed.SessionTitle)
        : null,
      "error" => Deserialize<AssistantErrorEventJson>(item.Data) is { } error
        ? new AssistantStreamChunk(
            AssistantStreamChunkKind.Error,
            ErrorCode: error.Code,
            ErrorMessage: error.Message)
        : null,
      _ => null
    };
  }

  private static T? Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json, JsonOptions);

  private async Task<Result<T>> SendJsonAsync<T>(
    HttpRequestMessage request,
    string fallbackMessage,
    CancellationToken ct)
  {
    using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
    timeoutCts.CancelAfter(StandardTimeout);

    HttpResponseMessage response;
    try
    {
      response = await _http.SendAsync(request, timeoutCts.Token);
    }
    catch (OperationCanceledException) when (ct.IsCancellationRequested)
    {
      return Result.Failure<T>(new Error("assistant.cancelled", "Operação cancelada.", ErrorType.Validation));
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
    {
      return Result.Failure<T>(CreateOfflineError());
    }

    using (response)
    {
      if (response.IsSuccessStatusCode)
      {
        var payload = await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
        return payload is not null
          ? Result.Success(payload)
          : Result.Failure<T>(new Error(
              "assistant.invalid_response",
              "Resposta inesperada do servidor.",
              ErrorType.ExternalFailure));
      }

      var error = await MapHttpFailureAsync(response, fallbackMessage, ct);
      return Result.Failure<T>(error);
    }
  }

  private HttpRequestMessage CreateAuthenticatedRequest(HttpMethod method, string relativeUrl)
  {
    var request = new HttpRequestMessage(method, new Uri(_baseUri, relativeUrl));
    if (!string.IsNullOrEmpty(_session.AccessToken))
    {
      request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _session.AccessToken);
    }

    return request;
  }

  private static Error CreateOfflineError() => new(
    "assistant.offline",
    "Sem conexão com o servidor no momento. O Assistente requer internet para responder.",
    ErrorType.ExternalFailure);

  private static async Task<Error> MapHttpFailureAsync(
    HttpResponseMessage response,
    string fallbackMessage,
    CancellationToken ct)
  {
    try
    {
      var raw = await response.Content.ReadAsStringAsync(ct);
      if (!string.IsNullOrWhiteSpace(raw))
      {
        using var doc = JsonDocument.Parse(raw);
        var root = doc.RootElement;
        if (root.TryGetProperty("code", out var codeEl))
        {
          var code = codeEl.GetString();
          if (!string.IsNullOrWhiteSpace(code))
          {
            var message = root.TryGetProperty("title", out var titleEl) && !string.IsNullOrWhiteSpace(titleEl.GetString())
              ? titleEl.GetString()!
              : fallbackMessage;
            var errorType = root.TryGetProperty("errorType", out var typeEl)
              && Enum.TryParse<ErrorType>(typeEl.GetString(), ignoreCase: true, out var parsed)
                ? parsed
                : MapStatusToErrorType(response.StatusCode);
            return new Error(code, message, errorType);
          }
        }
      }
    }
    catch (JsonException)
    {
      // Corpo não-JSON cai no mapeamento padrão por status HTTP.
    }

    return response.StatusCode switch
    {
      HttpStatusCode.Unauthorized => new Error(
        "assistant.unauthorized",
        "Sua sessão expirou. Entre novamente na sua conta.",
        ErrorType.Unauthorized),
      HttpStatusCode.Forbidden => new Error(
        "assistant.subscription_required",
        "Este recurso é exclusivo para assinantes ativos do LITURG.",
        ErrorType.Forbidden),
      HttpStatusCode.NotFound => new Error(
        "assistant.session_not_found",
        "A conversa solicitada não foi encontrada.",
        ErrorType.NotFound),
      HttpStatusCode.TooManyRequests => new Error(
        "assistant.rate_limited",
        "Você atingiu o limite de perguntas por enquanto. Aguarde um instante e tente novamente.",
        ErrorType.RateLimit),
      HttpStatusCode.BadRequest => new Error(
        "assistant.validation",
        "Verifique o texto da sua pergunta e tente novamente.",
        ErrorType.Validation),
      _ => new Error(
        "assistant.unavailable",
        fallbackMessage,
        ErrorType.ExternalFailure)
    };
  }

  private static ErrorType MapStatusToErrorType(HttpStatusCode statusCode) => statusCode switch
  {
    HttpStatusCode.Unauthorized => ErrorType.Unauthorized,
    HttpStatusCode.Forbidden => ErrorType.Forbidden,
    HttpStatusCode.NotFound => ErrorType.NotFound,
    HttpStatusCode.TooManyRequests => ErrorType.RateLimit,
    HttpStatusCode.BadRequest => ErrorType.Validation,
    _ => ErrorType.ExternalFailure
  };
}
