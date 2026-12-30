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
/// Cliente HTTP tipado para comunicação com os endpoints <c>/api/v1/biblia/*</c> do módulo <c>Bible</c>.
/// </summary>
/// <param name="http">Cliente HTTP autenticado configurado no host.</param>
/// <param name="configuration">Configuração com <c>Api:BaseUrl</c>.</param>
/// <param name="session">Armazenamento local da sessão autenticada.</param>
public sealed class BibleChallengeApiClient(
  HttpClient http,
  IConfiguration configuration,
  IAccountSessionStore session) : IBibleChallengeApiClient
{
  /// <summary>
  /// Código de erro padrão retornado quando o dispositivo está sem conexão com a API.
  /// </summary>
  public const string OfflineErrorCode = "bible.offline";

  /// <summary>
  /// Código de erro de domínio retornado pelo servidor quando o prazo do ciclo já venceu no recálculo.
  /// </summary>
  public const string DeadlineExpiredErrorCode = "BibleChallenge.DeadlineExpired";

  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  private static readonly Error OfflineError = new(
    OfflineErrorCode,
    "Sem conexão com o servidor para atualizar o Desafio da Bíblia.",
    ErrorType.ExternalFailure);

  private static readonly Error UnauthorizedError = new(
    "bible.unauthorized",
    "É necessário estar autenticado para acessar o Desafio da Bíblia.",
    ErrorType.Validation);

  private static readonly Error UnexpectedError = new(
    "bible.unexpected",
    "Não foi possível concluir a operação no Desafio da Bíblia no momento.",
    ErrorType.ExternalFailure);

  /// <inheritdoc />
  public async Task<Result<BibleChallengeAchievementsSnapshot>> GetAchievementsSummaryAsync(
    CancellationToken ct = default)
  {
    var result = await SendAsync<ActiveBibleChallengeOverviewJson>(
      HttpMethod.Get,
      "api/v1/biblia/desafio",
      body: null,
      ct);

    if (result.IsFailure)
    {
      return Result.Failure<BibleChallengeAchievementsSnapshot>(result.Error);
    }

    if (result.Value.AchievementsSummary is not { } summary)
    {
      return Result.Success(BibleChallengeAchievementsSnapshot.Empty);
    }

    return Result.Success(ToAchievementsSnapshot(summary));
  }

  /// <inheritdoc />
  public Task<Result<ActiveBibleChallengeJson>> GetActiveChallengeAsync(
    DateOnly? referenceDate = null,
    CancellationToken ct = default)
  {
    var path = referenceDate is { } date
      ? $"api/v1/biblia/desafio?referenceDate={date:yyyy-MM-dd}"
      : "api/v1/biblia/desafio";

    return SendAsync<ActiveBibleChallengeJson>(HttpMethod.Get, path, body: null, ct);
  }

  /// <inheritdoc />
  public Task<Result<ActiveBibleChallengeJson>> StartChallengeAsync(
    DateOnly? startDate = null,
    DateOnly? referenceDate = null,
    CancellationToken ct = default) =>
    SendAsync<ActiveBibleChallengeJson>(
      HttpMethod.Post,
      "api/v1/biblia/desafio/iniciar",
      new StartBibleChallengeRequestJson(startDate, referenceDate),
      ct);

  /// <inheritdoc />
  public Task<Result<RestartBibleChallengeResultJson>> RestartChallengeAsync(
    DateOnly? startDate = null,
    DateOnly? referenceDate = null,
    CancellationToken ct = default) =>
    SendAsync<RestartBibleChallengeResultJson>(
      HttpMethod.Post,
      "api/v1/biblia/desafio/reiniciar",
      new RestartBibleChallengeRequestJson(startDate, referenceDate),
      ct);

  /// <inheritdoc />
  public Task<Result<BibleChallengeScheduleJson>> GetScheduleAsync(
    int? page = null,
    int? pageSize = null,
    string? status = null,
    CancellationToken ct = default)
  {
    var queryParts = new List<string>();
    if (page.HasValue)
    {
      queryParts.Add($"page={page.Value}");
    }

    if (pageSize.HasValue)
    {
      queryParts.Add($"pageSize={pageSize.Value}");
    }

    if (!string.IsNullOrWhiteSpace(status))
    {
      queryParts.Add($"status={Uri.EscapeDataString(status.Trim())}");
    }

    var path = queryParts.Count == 0
      ? "api/v1/biblia/desafio/cronograma"
      : "api/v1/biblia/desafio/cronograma?" + string.Join("&", queryParts);

    return SendAsync<BibleChallengeScheduleJson>(HttpMethod.Get, path, body: null, ct);
  }

  /// <inheritdoc />
  public Task<Result<BibleDayReadingJson>> GetDayReadingAsync(
    int dayNumber,
    CancellationToken ct = default) =>
    SendAsync<BibleDayReadingJson>(
      HttpMethod.Get,
      $"api/v1/biblia/desafio/dias/{dayNumber}",
      body: null,
      ct);

  /// <inheritdoc />
  public Task<Result<BibleChapterTextJson>> GetChapterTextAsync(
    int canonicalIndex,
    CancellationToken ct = default) =>
    SendAsync<BibleChapterTextJson>(
      HttpMethod.Get,
      $"api/v1/biblia/capitulos/{canonicalIndex}",
      body: null,
      ct);

  /// <inheritdoc />
  public Task<Result<ChapterCompletionUpdateJson>> SetChapterCompletionAsync(
    int canonicalIndex,
    bool isCompleted,
    DateOnly? completedOnDate = null,
    CancellationToken ct = default) =>
    SendAsync<ChapterCompletionUpdateJson>(
      HttpMethod.Put,
      $"api/v1/biblia/desafio/capitulos/{canonicalIndex}",
      new SetChapterCompletionRequestJson(isCompleted, completedOnDate),
      ct);

  /// <inheritdoc />
  public Task<Result<CompleteChallengeDayResultJson>> CompleteDayAsync(
    int dayNumber,
    DateOnly? completedOnDate = null,
    CancellationToken ct = default) =>
    SendAsync<CompleteChallengeDayResultJson>(
      HttpMethod.Post,
      $"api/v1/biblia/desafio/dias/{dayNumber}/concluir",
      new CompleteChallengeDayRequestJson(completedOnDate),
      ct);

  /// <inheritdoc />
  public Task<Result<RecalculatePaceResultJson>> RecalculatePaceAsync(
    DateOnly? newTargetEndDate = null,
    DateOnly? referenceDate = null,
    bool previewOnly = false,
    CancellationToken ct = default) =>
    SendAsync<RecalculatePaceResultJson>(
      HttpMethod.Post,
      "api/v1/biblia/desafio/recalcular",
      new RecalculateBibleChallengePaceRequestJson(newTargetEndDate, referenceDate, previewOnly),
      ct);

  /// <inheritdoc />
  public async Task<Result<IReadOnlyList<BibleChallengeCycleSummaryJson>>> ListCyclesAsync(
    CancellationToken ct = default)
  {
    var result = await SendAsync<BibleChallengeCyclesJson>(
      HttpMethod.Get,
      "api/v1/biblia/desafio/ciclos",
      body: null,
      ct);

    return result.IsSuccess
      ? Result.Success<IReadOnlyList<BibleChallengeCycleSummaryJson>>(result.Value.Cycles)
      : Result.Failure<IReadOnlyList<BibleChallengeCycleSummaryJson>>(result.Error);
  }

  /// <summary>
  /// Converte <see cref="BibleChallengeAchievementsSummaryJson"/> para o snapshot de domínio do cliente.
  /// </summary>
  /// <param name="summary">Resumo JSON retornado pela API.</param>
  /// <returns>Snapshot pronto para avaliação de conquistas.</returns>
  internal static BibleChallengeAchievementsSnapshot ToAchievementsSnapshot(
    BibleChallengeAchievementsSummaryJson summary) =>
    new(
      TotalCompletedDays: summary.TotalCompletedDays,
      LongestStreakDays: summary.LongestStreakDays,
      PentateuchCompletedBooks: summary.PentateuchCompletedBooks,
      GospelsCompletedBooks: summary.GospelsCompletedBooks,
      OldTestamentCompletedBooks: summary.OldTestamentCompletedBooks,
      NewTestamentCompletedBooks: summary.NewTestamentCompletedBooks,
      CompletedCyclesCount: summary.CompletedCyclesCount);

  private async Task<Result<T>> SendAsync<T>(
    HttpMethod method,
    string relativePath,
    object? body,
    CancellationToken ct)
  {
    if (!session.IsAuthenticated || string.IsNullOrWhiteSpace(session.AccessToken))
    {
      return Result.Failure<T>(UnauthorizedError);
    }

    try
    {
      using var request = new HttpRequestMessage(method, BuildUri(relativePath));
      request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
      if (body is not null)
      {
        request.Content = JsonContent.Create(body, options: JsonOptions);
      }

      using var response = await http.SendAsync(request, ct);
      if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
      {
        return Result.Failure<T>(UnauthorizedError);
      }

      if (!response.IsSuccessStatusCode)
      {
        var error = await ReadProblemErrorAsync(response, ct);
        return Result.Failure<T>(error);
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
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
    {
      return Result.Failure<T>(OfflineError);
    }
  }

  private static async Task<Error> ReadProblemErrorAsync(HttpResponseMessage response, CancellationToken ct)
  {
    var fallbackType = response.StatusCode switch
    {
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
        return UnexpectedError with { ErrorType = fallbackType };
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
        : (!string.IsNullOrWhiteSpace(detail) ? detail : UnexpectedError.Message);

      return new Error(
        string.IsNullOrWhiteSpace(code) ? UnexpectedError.Code : code,
        message,
        fallbackType);
    }
    catch (JsonException)
    {
      return UnexpectedError with { ErrorType = fallbackType };
    }
  }

  private Uri BuildUri(string relativePath)
  {
    var baseUrl = configuration["Api:BaseUrl"];
    if (!string.IsNullOrWhiteSpace(baseUrl))
    {
      return new Uri(baseUrl.TrimEnd('/') + "/" + relativePath.TrimStart('/'));
    }

    if (http.BaseAddress is not null)
    {
      return new Uri(http.BaseAddress, relativePath.TrimStart('/'));
    }

    return new Uri("http://localhost:5001/" + relativePath.TrimStart('/'));
  }
}
