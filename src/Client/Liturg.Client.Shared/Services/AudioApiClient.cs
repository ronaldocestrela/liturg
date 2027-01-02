using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Liturg.SharedKernel;
using Microsoft.Extensions.Configuration;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Códigos de erro padronizados retornados pelo cliente HTTP do módulo <c>Audio</c>.
/// </summary>
public static class AudioClientErrors
{
  /// <summary>
  /// Código retornado quando o dispositivo está sem conexão com a API.
  /// </summary>
  public const string OfflineCode = "audio.offline";

  /// <summary>
  /// Código retornado quando a síntese sob demanda excede o tempo limite HTTP do cliente.
  /// </summary>
  public const string TimeoutCode = "audio.timeout";

  /// <summary>
  /// Código retornado quando o usuário não está autenticado para acessar rotas pagas de áudio.
  /// </summary>
  public const string UnauthorizedCode = "audio.unauthorized";

  /// <summary>
  /// Código retornado quando o usuário autenticado não possui assinatura ativa (<c>403 Forbidden</c>).
  /// </summary>
  public const string InactiveSubscriptionCode = "Subscriptions.InactiveSubscription";

  /// <summary>
  /// Código retornado em falhas inesperadas de desserialização ou transporte.
  /// </summary>
  public const string UnexpectedCode = "audio.unexpected";
}

/// <summary>
/// Cliente HTTP tipado para comunicação com os endpoints <c>/api/v1/audio/*</c> (ADR-0056 e ADR-0057).
/// </summary>
/// <param name="audioHttp">Wrapper de <see cref="HttpClient"/> com timeout estendido para geração sob demanda.</param>
/// <param name="configuration">Configuração contendo <c>Api:BaseUrl</c>.</param>
/// <param name="session">Armazenamento local da sessão autenticada.</param>
public sealed class AudioApiClient(
  AudioHttpClient audioHttp,
  IConfiguration configuration,
  IAccountSessionStore session) : IAudioApiClient
{
  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  private static readonly Error OfflineError = new(
    AudioClientErrors.OfflineCode,
    "Sem conexão com o servidor para carregar a narração em áudio.",
    ErrorType.ExternalFailure);

  private static readonly Error TimeoutError = new(
    AudioClientErrors.TimeoutCode,
    "A preparação do áudio levou mais tempo que o esperado. O servidor continua finalizando a faixa — tente tocar novamente em alguns segundos.",
    ErrorType.ExternalFailure);

  private static readonly Error UnauthorizedError = new(
    AudioClientErrors.UnauthorizedCode,
    "Entre na sua conta para ouvir a narração completa.",
    ErrorType.Unauthorized);

  private static readonly Error InactiveSubscriptionError = new(
    AudioClientErrors.InactiveSubscriptionCode,
    "A narração em áudio completa é exclusiva para assinantes ativos do LITURG.",
    ErrorType.Forbidden);

  private static readonly Error UnexpectedError = new(
    AudioClientErrors.UnexpectedCode,
    "Não foi possível carregar a narração em áudio no momento.",
    ErrorType.ExternalFailure);

  private readonly HttpClient _http = audioHttp?.Client ?? throw new ArgumentNullException(nameof(audioHttp));

  /// <inheritdoc />
  public Task<Result<FreeVoiceSampleJson>> GetFreeSampleAsync(CancellationToken ct = default) =>
    SendAsync<FreeVoiceSampleJson>("api/v1/audio/amostra", requiresAuth: false, ct);

  /// <inheritdoc />
  public Task<Result<LiturgyWordAudioPlaylistJson>> GetLiturgyWordPlaylistAsync(
    DateOnly date,
    CancellationToken ct = default) =>
    SendAsync<LiturgyWordAudioPlaylistJson>(
      $"api/v1/audio/liturgia/{date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}",
      requiresAuth: true,
      ct);

  /// <inheritdoc />
  public Task<Result<AudioTrackJson>> GetBibleChapterAsync(
    int canonicalIndex,
    CancellationToken ct = default) =>
    SendAsync<AudioTrackJson>(
      $"api/v1/audio/biblia/capitulos/{canonicalIndex}",
      requiresAuth: true,
      ct);

  /// <inheritdoc />
  public Task<Result<BibleDayAudioPlaylistJson>> GetBibleDayPlaylistAsync(
    int dayNumber,
    CancellationToken ct = default) =>
    SendAsync<BibleDayAudioPlaylistJson>(
      $"api/v1/audio/biblia/dias/{dayNumber}",
      requiresAuth: true,
      ct);

  private async Task<Result<T>> SendAsync<T>(
    string relativePath,
    bool requiresAuth,
    CancellationToken ct)
  {
    if (requiresAuth && (!session.IsAuthenticated || string.IsNullOrWhiteSpace(session.AccessToken)))
    {
      return Result.Failure<T>(UnauthorizedError);
    }

    try
    {
      using var request = new HttpRequestMessage(HttpMethod.Get, BuildUri(relativePath));
      if (requiresAuth && !string.IsNullOrWhiteSpace(session.AccessToken))
      {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
      }

      using var response = await _http.SendAsync(request, ct);
      if (response.StatusCode == HttpStatusCode.Unauthorized)
      {
        return Result.Failure<T>(UnauthorizedError);
      }

      if (response.StatusCode == HttpStatusCode.Forbidden)
      {
        var forbiddenError = await ReadProblemErrorAsync(response, ct, InactiveSubscriptionError);
        return Result.Failure<T>(forbiddenError);
      }

      if (!response.IsSuccessStatusCode)
      {
        var problemError = await ReadProblemErrorAsync(response, ct, UnexpectedError);
        return Result.Failure<T>(problemError);
      }

      var payload = await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
      if (payload is null)
      {
        return Result.Failure<T>(UnexpectedError);
      }

      return Result.Success(payload);
    }
    catch (OperationCanceledException) when (ct.IsCancellationRequested)
    {
      throw;
    }
    catch (TaskCanceledException)
    {
      return Result.Failure<T>(TimeoutError);
    }
    catch (Exception ex) when (ex is HttpRequestException or JsonException)
    {
      return Result.Failure<T>(OfflineError);
    }
  }

  private static async Task<Error> ReadProblemErrorAsync(
    HttpResponseMessage response,
    CancellationToken ct,
    Error fallback)
  {
    var fallbackType = response.StatusCode switch
    {
      HttpStatusCode.Unauthorized => ErrorType.Unauthorized,
      HttpStatusCode.Forbidden => ErrorType.Forbidden,
      HttpStatusCode.NotFound => ErrorType.NotFound,
      HttpStatusCode.BadRequest => ErrorType.Validation,
      HttpStatusCode.UnprocessableEntity => ErrorType.Conflict,
      HttpStatusCode.TooManyRequests => ErrorType.RateLimit,
      _ => ErrorType.ExternalFailure
    };

    try
    {
      var raw = await response.Content.ReadAsStringAsync(ct);
      if (string.IsNullOrWhiteSpace(raw))
      {
        return fallback with { ErrorType = fallbackType };
      }

      using var doc = JsonDocument.Parse(raw);
      var root = doc.RootElement;
      var code = root.TryGetProperty("code", out var codeProp) && codeProp.ValueKind == JsonValueKind.String
        ? codeProp.GetString()
        : null;
      var title = root.TryGetProperty("title", out var titleProp) && titleProp.ValueKind == JsonValueKind.String
        ? titleProp.GetString()
        : null;
      var detail = root.TryGetProperty("detail", out var detailProp) && detailProp.ValueKind == JsonValueKind.String
        ? detailProp.GetString()
        : null;

      var message = !string.IsNullOrWhiteSpace(title)
        ? title
        : (!string.IsNullOrWhiteSpace(detail) ? detail : fallback.Message);

      return new Error(
        string.IsNullOrWhiteSpace(code) ? fallback.Code : code,
        message,
        fallbackType);
    }
    catch (JsonException)
    {
      return fallback with { ErrorType = fallbackType };
    }
  }

  private Uri BuildUri(string relativePath)
  {
    var baseUrl = configuration["Api:BaseUrl"];
    if (!string.IsNullOrWhiteSpace(baseUrl))
    {
      return new Uri(baseUrl.TrimEnd('/') + "/" + relativePath.TrimStart('/'));
    }

    if (_http.BaseAddress is not null)
    {
      return new Uri(_http.BaseAddress, relativePath.TrimStart('/'));
    }

    return new Uri("http://localhost:5001/" + relativePath.TrimStart('/'));
  }
}
