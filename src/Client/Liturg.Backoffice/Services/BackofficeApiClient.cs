using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Liturg.Backoffice.Contracts;
using Liturg.SharedKernel;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Liturg.Backoffice.Services;

/// <summary>
/// Cliente HTTP tipado do Backoffice que consome <c>/api/v1/admin/*</c>, aplica autenticação Bearer
/// e converte falhas HTTP/rede em <see cref="Result{T}"/> sem lançar exceções para fluxos esperados.
/// </summary>
public sealed class BackofficeApiClient : IBackofficeApiClient
{
  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  private readonly HttpClient _http;
  private readonly IBackofficeSessionStore _session;
  private readonly ILogger<BackofficeApiClient> _logger;

  /// <summary>
  /// Inicializa o cliente HTTP do Backoffice.
  /// </summary>
  /// <param name="http">Instância configurada de <see cref="HttpClient"/> com <c>BaseAddress</c> da API.</param>
  /// <param name="session">Armazenamento da sessão administrativa vigente.</param>
  /// <param name="logger">Logger opcional para diagnóstico de falhas de rede/timeout.</param>
  public BackofficeApiClient(
    HttpClient http,
    IBackofficeSessionStore session,
    ILogger<BackofficeApiClient>? logger = null)
  {
    ArgumentNullException.ThrowIfNull(http);
    ArgumentNullException.ThrowIfNull(session);

    _http = http;
    _session = session;
    _logger = logger ?? NullLogger<BackofficeApiClient>.Instance;
  }

  /// <inheritdoc />
  public Task<Result<BackofficeSessionModel>> LoginAsync(string email, string password, CancellationToken ct = default) =>
    SendJsonAsync<BackofficeSessionModel>(
      HttpMethod.Post,
      "api/v1/admin/auth/login",
      new BackofficeLoginRequest(email, password),
      authenticated: false,
      ct);

  /// <inheritdoc />
  public Task<Result> LogoutAsync(string refreshToken, CancellationToken ct = default) =>
    SendNoContentAsync(
      HttpMethod.Post,
      "api/v1/admin/auth/logout",
      new BackofficeRefreshRequest(refreshToken),
      authenticated: true,
      ct);

  /// <inheritdoc />
  public Task<Result<BackofficeOperatorModel>> GetMeAsync(CancellationToken ct = default) =>
    SendJsonAsync<BackofficeOperatorModel>(HttpMethod.Get, "api/v1/admin/auth/me", body: null, authenticated: true, ct);

  /// <inheritdoc />
  public Task<Result<AdminUserListPageModel>> ListUsersAsync(AdminUsersQueryFilter filter, CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(filter);

    var query = BuildQuery(
      ("search", filter.Search),
      ("status", filter.Status),
      ("role", filter.Role),
      ("subscriptionStatus", filter.SubscriptionStatus),
      ("provider", filter.Provider),
      ("createdFromUtc", FormatUtcParam(filter.CreatedFromUtc)),
      ("createdToUtc", FormatUtcParam(filter.CreatedToUtc)),
      ("page", filter.Page.ToString(CultureInfo.InvariantCulture)),
      ("pageSize", filter.PageSize.ToString(CultureInfo.InvariantCulture)));

    return SendJsonAsync<AdminUserListPageModel>(HttpMethod.Get, $"api/v1/admin/users{query}", body: null, authenticated: true, ct);
  }

  /// <inheritdoc />
  public Task<Result<AdminUser360Model>> GetUserDetailAsync(Guid userId, CancellationToken ct = default) =>
    SendJsonAsync<AdminUser360Model>(HttpMethod.Get, $"api/v1/admin/users/{userId:D}", body: null, authenticated: true, ct);

  /// <inheritdoc />
  public Task<Result<AdminUserLifecycleModel>> SuspendUserAsync(Guid userId, string reason, CancellationToken ct = default) =>
    SendJsonAsync<AdminUserLifecycleModel>(
      HttpMethod.Post,
      $"api/v1/admin/users/{userId:D}/suspend",
      new AdminActionReasonRequest(reason),
      authenticated: true,
      ct);

  /// <inheritdoc />
  public Task<Result<AdminUserLifecycleModel>> ReactivateUserAsync(Guid userId, string reason, CancellationToken ct = default) =>
    SendJsonAsync<AdminUserLifecycleModel>(
      HttpMethod.Post,
      $"api/v1/admin/users/{userId:D}/reactivate",
      new AdminActionReasonRequest(reason),
      authenticated: true,
      ct);

  /// <inheritdoc />
  public Task<Result<AdminUserSessionsRevokedModel>> RevokeUserSessionsAsync(Guid userId, string reason, CancellationToken ct = default) =>
    SendJsonAsync<AdminUserSessionsRevokedModel>(
      HttpMethod.Post,
      $"api/v1/admin/users/{userId:D}/sessions/revoke",
      new AdminActionReasonRequest(reason),
      authenticated: true,
      ct);

  /// <inheritdoc />
  public Task<Result<AdminUserRoleChangedModel>> ChangeUserRoleAsync(Guid userId, string role, string reason, CancellationToken ct = default) =>
    SendJsonAsync<AdminUserRoleChangedModel>(
      HttpMethod.Put,
      $"api/v1/admin/users/{userId:D}/role",
      new AdminChangeRoleRequest(role, reason),
      authenticated: true,
      ct);

  /// <inheritdoc />
  public Task<Result<AdminSubscriptionSummaryModel>> OverrideUserSubscriptionAsync(
    Guid userId,
    AdminSubscriptionOverrideRequest request,
    CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(request);

    return SendJsonAsync<AdminSubscriptionSummaryModel>(
      HttpMethod.Post,
      $"api/v1/admin/users/{userId:D}/subscription/override",
      request,
      authenticated: true,
      ct);
  }

  /// <inheritdoc />
  public Task<Result<AdminSubscriptionSummaryModel>> ReconcileUserSubscriptionAsync(
    Guid userId,
    string reason,
    CancellationToken ct = default) =>
    SendJsonAsync<AdminSubscriptionSummaryModel>(
      HttpMethod.Post,
      $"api/v1/admin/users/{userId:D}/subscription/reconcile",
      new AdminActionReasonRequest(reason),
      authenticated: true,
      ct);

  /// <inheritdoc />
  public Task<Result<AdminUserAssistantQuotaModel>> SetUserLlmQuotaAsync(
    Guid userId,
    AdminLlmQuotaOverrideRequest request,
    CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(request);

    return SendJsonAsync<AdminUserAssistantQuotaModel>(
      HttpMethod.Put,
      $"api/v1/admin/users/{userId:D}/llm-quota",
      request,
      authenticated: true,
      ct);
  }

  /// <inheritdoc />
  public Task<Result<AdminAuditLogPageModel>> ListAuditLogsAsync(AdminAuditLogsQueryFilter filter, CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(filter);

    var query = BuildQuery(
      ("actorUserId", filter.ActorUserId?.ToString("D")),
      ("actorEmail", filter.ActorEmail),
      ("action", filter.Action),
      ("targetType", filter.TargetType),
      ("targetId", filter.TargetId),
      ("fromUtc", FormatUtcParam(filter.FromUtc)),
      ("toUtc", FormatUtcParam(filter.ToUtc)),
      ("page", filter.Page.ToString(CultureInfo.InvariantCulture)),
      ("pageSize", filter.PageSize.ToString(CultureInfo.InvariantCulture)));

    return SendJsonAsync<AdminAuditLogPageModel>(HttpMethod.Get, $"api/v1/admin/audit-logs{query}", body: null, authenticated: true, ct);
  }

  /// <inheritdoc />
  public Task<Result<AdminLlmOverviewModel>> GetLlmOverviewAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    CancellationToken ct = default)
  {
    var query = BuildQuery(("from", FormatUtcParam(fromUtc)), ("to", FormatUtcParam(toUtc)));
    return SendJsonAsync<AdminLlmOverviewModel>(HttpMethod.Get, $"api/v1/admin/llm/overview{query}", body: null, authenticated: true, ct);
  }

  /// <inheritdoc />
  public Task<Result<AdminLlmTimeseriesModel>> GetLlmTimeseriesAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    string granularity,
    CancellationToken ct = default)
  {
    var query = BuildQuery(
      ("from", FormatUtcParam(fromUtc)),
      ("to", FormatUtcParam(toUtc)),
      ("granularity", granularity));
    return SendJsonAsync<AdminLlmTimeseriesModel>(HttpMethod.Get, $"api/v1/admin/llm/timeseries{query}", body: null, authenticated: true, ct);
  }

  /// <inheritdoc />
  public Task<Result<AdminLlmByModelModel>> GetLlmByModelAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    CancellationToken ct = default)
  {
    var query = BuildQuery(("from", FormatUtcParam(fromUtc)), ("to", FormatUtcParam(toUtc)));
    return SendJsonAsync<AdminLlmByModelModel>(HttpMethod.Get, $"api/v1/admin/llm/by-model{query}", body: null, authenticated: true, ct);
  }

  /// <inheritdoc />
  public Task<Result<AdminLlmTopUsersModel>> GetLlmTopUsersAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    int limit = 20,
    CancellationToken ct = default)
  {
    var query = BuildQuery(
      ("from", FormatUtcParam(fromUtc)),
      ("to", FormatUtcParam(toUtc)),
      ("limit", limit.ToString(CultureInfo.InvariantCulture)));
    return SendJsonAsync<AdminLlmTopUsersModel>(HttpMethod.Get, $"api/v1/admin/llm/top-users{query}", body: null, authenticated: true, ct);
  }

  /// <inheritdoc />
  public Task<Result<AdminLlmAnomaliesPageModel>> ListLlmAnomaliesAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    string? outcome = null,
    string? anomalyFlag = null,
    Guid? userId = null,
    int page = 1,
    int pageSize = 20,
    CancellationToken ct = default)
  {
    var query = BuildQuery(
      ("from", FormatUtcParam(fromUtc)),
      ("to", FormatUtcParam(toUtc)),
      ("outcome", outcome),
      ("anomalyFlag", anomalyFlag),
      ("userId", userId?.ToString("D")),
      ("page", page.ToString(CultureInfo.InvariantCulture)),
      ("pageSize", pageSize.ToString(CultureInfo.InvariantCulture)));

    return SendJsonAsync<AdminLlmAnomaliesPageModel>(HttpMethod.Get, $"api/v1/admin/llm/anomalies{query}", body: null, authenticated: true, ct);
  }

  /// <inheritdoc />
  public async Task<Result<BackofficeCsvExportFile>> ExportLlmCsvAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    CancellationToken ct = default)
  {
    var query = BuildQuery(("from", FormatUtcParam(fromUtc)), ("to", FormatUtcParam(toUtc)));
    using var request = CreateRequest(HttpMethod.Get, $"api/v1/admin/llm/export.csv{query}", body: null, authenticated: true);
    if (request is null)
    {
      return Result.Failure<BackofficeCsvExportFile>(UnauthenticatedError);
    }

    try
    {
      using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
      if (!response.IsSuccessStatusCode)
      {
        var error = await BackofficeProblemDetailsParser.ParseAsync(response, ct);
        return Result.Failure<BackofficeCsvExportFile>(error);
      }

      var content = await response.Content.ReadAsByteArrayAsync(ct);
      var fileName = ExtractFileName(response.Content.Headers.ContentDisposition)
        ?? $"liturg-llm-usage-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}.csv";
      var contentType = response.Content.Headers.ContentType?.ToString() ?? "text/csv; charset=utf-8";

      return Result.Success(new BackofficeCsvExportFile(fileName, contentType, content));
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
    {
      _logger.LogWarning(
        ex,
        "Falha de rede ao exportar CSV da API administrativa (GET {BaseAddress}api/v1/admin/llm/export.csv).",
        _http.BaseAddress);
      return Result.Failure<BackofficeCsvExportFile>(NetworkError);
    }
  }

  /// <inheritdoc />
  public Task<Result<AdminAudioMetricsModel>> GetAudioMetricsAsync(CancellationToken ct = default) =>
    SendJsonAsync<AdminAudioMetricsModel>(
      HttpMethod.Get,
      "api/v1/backoffice/audio/metricas",
      body: null,
      authenticated: true,
      ct);

  /// <inheritdoc />
  public Task<Result<AdminAudioTrackResultModel>> RegenerateAudioTrackAsync(
    AdminAudioRegenerateRequest request,
    CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(request);
    return SendJsonAsync<AdminAudioTrackResultModel>(
      HttpMethod.Post,
      "api/v1/backoffice/audio/regerar",
      request,
      authenticated: true,
      ct);
  }

  /// <inheritdoc />
  public Task<Result<AdminAudioPrewarmReportModel>> PrewarmLiturgyAudioAsync(
    string? date,
    CancellationToken ct = default) =>
    SendJsonAsync<AdminAudioPrewarmReportModel>(
      HttpMethod.Post,
      "api/v1/backoffice/audio/prewarm-liturgia",
      new AdminAudioPrewarmLiturgyRequest(date),
      authenticated: true,
      ct);

  private async Task<Result<T>> SendJsonAsync<T>(
    HttpMethod method,
    string relativeUri,
    object? body,
    bool authenticated,
    CancellationToken ct)
  {
    using var request = CreateRequest(method, relativeUri, body, authenticated);
    if (request is null)
    {
      return Result.Failure<T>(UnauthenticatedError);
    }

    try
    {
      using var response = await _http.SendAsync(request, ct);
      if (!response.IsSuccessStatusCode)
      {
        var error = await BackofficeProblemDetailsParser.ParseAsync(response, ct);
        return Result.Failure<T>(error);
      }

      var payload = await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
      if (payload is null)
      {
        return Result.Failure<T>(new Error(
          "Backoffice.InvalidPayload",
          "A API administrativa retornou uma resposta vazia inesperada.",
          ErrorType.ExternalFailure));
      }

      return Result.Success(payload);
    }
    catch (JsonException)
    {
      return Result.Failure<T>(new Error(
        "Backoffice.InvalidJson",
        "Não foi possível interpretar a resposta da API administrativa.",
        ErrorType.ExternalFailure));
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
    {
      _logger.LogWarning(
        ex,
        "Falha de rede ao chamar a API administrativa ({Method} {BaseAddress}{RelativeUri}).",
        method,
        _http.BaseAddress,
        relativeUri);
      return Result.Failure<T>(NetworkError);
    }
  }

  private async Task<Result> SendNoContentAsync(
    HttpMethod method,
    string relativeUri,
    object? body,
    bool authenticated,
    CancellationToken ct)
  {
    using var request = CreateRequest(method, relativeUri, body, authenticated);
    if (request is null)
    {
      return Result.Failure(UnauthenticatedError);
    }

    try
    {
      using var response = await _http.SendAsync(request, ct);
      if (!response.IsSuccessStatusCode)
      {
        var error = await BackofficeProblemDetailsParser.ParseAsync(response, ct);
        return Result.Failure(error);
      }

      return Result.Success();
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
    {
      _logger.LogWarning(
        ex,
        "Falha de rede ao chamar a API administrativa ({Method} {BaseAddress}{RelativeUri}).",
        method,
        _http.BaseAddress,
        relativeUri);
      return Result.Failure(NetworkError);
    }
  }

  private HttpRequestMessage? CreateRequest(HttpMethod method, string relativeUri, object? body, bool authenticated)
  {
    var request = new HttpRequestMessage(method, relativeUri);
    if (authenticated)
    {
      var token = _session.AccessToken;
      if (string.IsNullOrWhiteSpace(token))
      {
        request.Dispose();
        return null;
      }

      request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    if (body is not null)
    {
      request.Content = JsonContent.Create(body, options: JsonOptions);
    }

    return request;
  }

  private static string BuildQuery(params (string Key, string? Value)[] parameters)
  {
    var parts = new List<string>(parameters.Length);
    foreach (var (key, value) in parameters)
    {
      if (string.IsNullOrWhiteSpace(value))
      {
        continue;
      }

      parts.Add($"{Uri.EscapeDataString(key)}={Uri.EscapeDataString(value)}");
    }

    return parts.Count == 0 ? string.Empty : "?" + string.Join("&", parts);
  }

  private static string? FormatUtcParam(DateTimeOffset? value) =>
    value?.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

  private static string? ExtractFileName(ContentDispositionHeaderValue? header)
  {
    var raw = header?.FileNameStar ?? header?.FileName;
    return string.IsNullOrWhiteSpace(raw) ? null : raw.Trim('"');
  }

  private static readonly Error UnauthenticatedError = new(
    "Backoffice.Unauthenticated",
    "Sessão administrativa não iniciada. Faça login novamente.",
    ErrorType.Unauthorized);

  private static readonly Error NetworkError = new(
    "Backoffice.NetworkUnavailable",
    "Não foi possível conectar à API administrativa. Verifique a conexão e tente novamente.",
    ErrorType.ExternalFailure);
}
