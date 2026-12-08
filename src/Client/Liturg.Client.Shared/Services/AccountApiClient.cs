using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Liturg.Client.Shared.ApiContracts;
using Liturg.Client.Shared.Abstractions;
using Liturg.SharedKernel;
using Microsoft.Extensions.Configuration;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Chamadas HTTP às rotas de conta.
/// </summary>
public sealed class AccountApiClient
{
  private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(6);
  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  private readonly HttpClient _http;
  private readonly Uri _baseUri;
  private readonly IAccountSessionStore _session;

  /// <summary>
  /// Cria cliente com base URL compartilhada da API.
  /// </summary>
  public AccountApiClient(HttpClient http, IConfiguration configuration, IAccountSessionStore session)
  {
    var baseUrl = configuration["Api:BaseUrl"]
      ?? throw new InvalidOperationException("Api:BaseUrl não configurada.");
    _http = http;
    _baseUri = new Uri(baseUrl.TrimEnd('/') + "/");
    _session = session;
  }

  /// <summary>
  /// Cadastro com retorno estruturado em <see cref="Result{T}"/>.
  /// </summary>
  public Task<Result<SessionJson>> RegisterAsync(string email, string password, string displayName, CancellationToken ct) =>
    PostSessionResultAsync("conta/cadastro", new { email, password, displayName }, isRegister: true, ct);

  /// <summary>
  /// Entrada por senha com retorno estruturado em <see cref="Result{T}"/>.
  /// </summary>
  public Task<Result<SessionJson>> SignInAsync(string email, string password, CancellationToken ct) =>
    PostSessionResultAsync("conta/entrar", new { email, password }, isRegister: false, ct);

  /// <summary>
  /// Refresh.
  /// </summary>
  public async Task<SessionJson?> RefreshAsync(string refreshToken, CancellationToken ct)
  {
    var result = await PostSessionResultAsync("conta/atualizar-token", new { refreshToken }, isRegister: false, ct);
    return result.IsSuccess ? result.Value : null;
  }

  /// <summary>
  /// Consulta a disponibilidade e os identificadores públicos dos provedores de login social.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Lista de provedores suportados em <see cref="Result{T}"/>.</returns>
  public async Task<Result<IReadOnlyList<ExternalProviderOptionJson>>> GetExternalProvidersAsync(CancellationToken ct)
  {
    using var timeoutCts = CreateTimeoutCts(ct);
    HttpResponseMessage response;
    try
    {
      response = await _http.GetAsync(BuildUri("conta/provedores"), timeoutCts.Token);
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
    {
      return Result.Failure<IReadOnlyList<ExternalProviderOptionJson>>(new Error(
        "account.offline",
        "Sem conexão com o servidor no momento. Tente novamente quando estiver online.",
        ErrorType.ExternalFailure));
    }

    using (response)
    {
      if (response.IsSuccessStatusCode)
      {
        var payload = await response.Content.ReadFromJsonAsync<ExternalProvidersJson>(JsonOptions, ct);
        return payload?.Providers is not null
          ? Result.Success<IReadOnlyList<ExternalProviderOptionJson>>(payload.Providers)
          : Result.Failure<IReadOnlyList<ExternalProviderOptionJson>>(new Error(
              "account.invalid_response",
              "Resposta inesperada do servidor. Tente novamente.",
              ErrorType.ExternalFailure));
      }

      if (response.StatusCode == HttpStatusCode.TooManyRequests)
      {
        return Result.Failure<IReadOnlyList<ExternalProviderOptionJson>>(new Error(
          "account.rate_limited",
          "Muitas tentativas em sequência. Aguarde um instante e tente novamente.",
          ErrorType.RateLimit));
      }

      return Result.Failure<IReadOnlyList<ExternalProviderOptionJson>>(new Error(
        "account.provider_unavailable",
        "Entrada social indisponível no momento.",
        ErrorType.ExternalFailure));
    }
  }

  /// <summary>
  /// Entrada social (id token) com retorno estruturado em <see cref="Result{T}"/>.
  /// </summary>
  /// <param name="provider">Identificador do provedor (<c>google</c>, <c>microsoft</c> ou <c>apple</c>).</param>
  /// <param name="idToken">Id token OIDC emitido pelo provedor.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Sessão autenticada ou falha previsível.</returns>
  public Task<Result<SessionJson>> SignInExternalAsync(string provider, string idToken, CancellationToken ct) =>
    PostSessionResultAsync($"conta/entrar/{provider}", new { idToken }, isRegister: false, isExternal: true, ct);

  /// <summary>
  /// Obtém os favoritos sincronizados na conta com retorno estruturado em <see cref="Result{T}"/>.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Documento versionado de favoritos ou falha previsível.</returns>
  public async Task<Result<FavoritesJson>> GetFavoritesAsync(CancellationToken ct)
  {
    using var request = CreateAuthenticatedRequest(HttpMethod.Get, "conta/favoritos");
    return await SendSyncJsonResultAsync<FavoritesJson>(
      request,
      conflictCode: "account.favorites_conflict",
      conflictMessage: "Os favoritos foram atualizados em outro dispositivo.",
      unavailableCode: "account.favorites_unavailable",
      unavailableMessage: "Não foi possível sincronizar os favoritos.",
      ct);
  }

  /// <summary>
  /// Grava os favoritos sincronizados com controle otimista de versão em <see cref="Result{T}"/>.
  /// </summary>
  /// <param name="version">Versão conhecida pelo cliente.</param>
  /// <param name="prayerIds">Identificadores das orações favoritas.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Documento atualizado ou falha previsível (incluindo conflito <c>422</c>).</returns>
  public async Task<Result<FavoritesJson>> PutFavoritesAsync(
    long version,
    IReadOnlyList<string> prayerIds,
    CancellationToken ct)
  {
    using var request = CreateAuthenticatedRequest(HttpMethod.Put, "conta/favoritos");
    request.Content = JsonContent.Create(new { version, prayerIds }, options: JsonOptions);
    return await SendSyncJsonResultAsync<FavoritesJson>(
      request,
      conflictCode: "account.favorites_conflict",
      conflictMessage: "Os favoritos foram atualizados em outro dispositivo.",
      unavailableCode: "account.favorites_unavailable",
      unavailableMessage: "Não foi possível sincronizar os favoritos.",
      ct);
  }

  /// <summary>
  /// Obtém as preferências de tema e escala sincronizadas na conta com retorno em <see cref="Result{T}"/>.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Documento versionado de preferências ou falha previsível.</returns>
  public async Task<Result<PreferencesJson>> GetPreferencesAsync(CancellationToken ct)
  {
    using var request = CreateAuthenticatedRequest(HttpMethod.Get, "conta/preferencias");
    return await SendSyncJsonResultAsync<PreferencesJson>(
      request,
      conflictCode: "account.preferences_conflict",
      conflictMessage: "As preferências foram atualizadas em outro dispositivo.",
      unavailableCode: "account.preferences_unavailable",
      unavailableMessage: "Não foi possível sincronizar as preferências.",
      ct);
  }

  /// <summary>
  /// Grava as preferências de tema e escala com controle otimista de versão em <see cref="Result{T}"/>.
  /// </summary>
  /// <param name="version">Versão conhecida pelo cliente.</param>
  /// <param name="appearance">Token da aparência (<c>pergaminho</c>, <c>vigilia</c> ou <c>sistema</c>).</param>
  /// <param name="readingScale">Escala de leitura selecionada.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Documento atualizado ou falha previsível (incluindo conflito <c>422</c>).</returns>
  public async Task<Result<PreferencesJson>> PutPreferencesAsync(
    long version,
    string appearance,
    decimal readingScale,
    CancellationToken ct)
  {
    using var request = CreateAuthenticatedRequest(HttpMethod.Put, "conta/preferencias");
    request.Content = JsonContent.Create(new { version, appearance, readingScale }, options: JsonOptions);
    return await SendSyncJsonResultAsync<PreferencesJson>(
      request,
      conflictCode: "account.preferences_conflict",
      conflictMessage: "As preferências foram atualizadas em outro dispositivo.",
      unavailableCode: "account.preferences_unavailable",
      unavailableMessage: "Não foi possível sincronizar as preferências.",
      ct);
  }

  /// <summary>
  /// Grava progresso de terço.
  /// </summary>
  public async Task<HttpResponseMessage> PutRosaryProgressAsync(
    string tipo,
    string conjunto,
    long version,
    int stepIndex,
    bool isCompleted,
    CancellationToken ct)
  {
    using var timeoutCts = CreateTimeoutCts(ct);
    using var request = CreateAuthenticatedRequest(
      HttpMethod.Put,
      $"conta/terco/{tipo}/{conjunto}/progresso");
    request.Content = JsonContent.Create(new { version, stepIndex, isCompleted }, options: JsonOptions);
    return await _http.SendAsync(request, timeoutCts.Token);
  }

  /// <summary>
  /// Obtém o histórico sincronizado de conclusões de terço com retorno estruturado em <see cref="Result{T}"/>.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Log versionado de conclusões ou falha previsível.</returns>
  public async Task<Result<CompletionsJson>> GetCompletionsAsync(CancellationToken ct)
  {
    using var request = CreateAuthenticatedRequest(HttpMethod.Get, "conta/terco/conclusoes");
    return await SendSyncJsonResultAsync<CompletionsJson>(
      request,
      conflictCode: "account.completions_conflict",
      conflictMessage: "O histórico de conclusões foi atualizado em outro dispositivo.",
      unavailableCode: "account.completions_unavailable",
      unavailableMessage: "Não foi possível sincronizar o histórico de conclusões.",
      ct);
  }

  /// <summary>
  /// Envia novas conclusões de terço de forma append-only com retorno estruturado em <see cref="Result{T}"/>.
  /// </summary>
  /// <param name="version">Versão conhecida pelo cliente.</param>
  /// <param name="entries">Entradas locais a acrescentar.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Log atualizado ou falha previsível (incluindo conflito de versão <c>422</c>).</returns>
  public async Task<Result<CompletionsJson>> AppendCompletionsAsync(
    long version,
    IReadOnlyList<RosaryCompletionEntryJson> entries,
    CancellationToken ct)
  {
    using var request = CreateAuthenticatedRequest(HttpMethod.Post, "conta/terco/conclusoes");
    request.Content = JsonContent.Create(new { version, entries }, options: JsonOptions);
    return await SendSyncJsonResultAsync<CompletionsJson>(
      request,
      conflictCode: "account.completions_conflict",
      conflictMessage: "O histórico de conclusões foi atualizado em outro dispositivo.",
      unavailableCode: "account.completions_unavailable",
      unavailableMessage: "Não foi possível sincronizar o histórico de conclusões.",
      ct);
  }

  /// <summary>
  /// Obtém o histórico append-only de atividades devocionais sincronizadas da conta.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Log versionado de atividades ou falha previsível.</returns>
  public async Task<Result<DevotionalActivitiesJson>> GetActivitiesAsync(CancellationToken ct)
  {
    using var request = CreateAuthenticatedRequest(HttpMethod.Get, "conta/atividades");
    return await SendSyncJsonResultAsync<DevotionalActivitiesJson>(
      request,
      conflictCode: "account.activities_conflict",
      conflictMessage: "O histórico de atividades foi atualizado em outro dispositivo.",
      unavailableCode: "account.activities_unavailable",
      unavailableMessage: "Não foi possível sincronizar o histórico de atividades.",
      ct);
  }

  /// <summary>
  /// Envia novas atividades devocionais de forma append-only com retorno estruturado em <see cref="Result{T}"/>.
  /// </summary>
  /// <param name="version">Versão conhecida pelo cliente.</param>
  /// <param name="entries">Entradas locais a acrescentar.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Log atualizado ou falha previsível (incluindo conflito de versão <c>422</c>).</returns>
  public async Task<Result<DevotionalActivitiesJson>> AppendActivitiesAsync(
    long version,
    IReadOnlyList<DevotionalActivityEntryJson> entries,
    CancellationToken ct)
  {
    using var request = CreateAuthenticatedRequest(HttpMethod.Post, "conta/atividades");
    request.Content = JsonContent.Create(new { version, entries }, options: JsonOptions);
    return await SendSyncJsonResultAsync<DevotionalActivitiesJson>(
      request,
      conflictCode: "account.activities_conflict",
      conflictMessage: "O histórico de atividades foi atualizado em outro dispositivo.",
      unavailableCode: "account.activities_unavailable",
      unavailableMessage: "Não foi possível sincronizar o histórico de atividades.",
      ct);
  }

  private async Task<Result<T>> SendSyncJsonResultAsync<T>(
    HttpRequestMessage request,
    string conflictCode,
    string conflictMessage,
    string unavailableCode,
    string unavailableMessage,
    CancellationToken ct)
  {
    using var timeoutCts = CreateTimeoutCts(ct);
    HttpResponseMessage response;
    try
    {
      response = await _http.SendAsync(request, timeoutCts.Token);
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
    {
      return Result.Failure<T>(new Error(
        "account.offline",
        "Sem conexão com o servidor no momento.",
        ErrorType.ExternalFailure));
    }

    using (response)
    {
      if (response.IsSuccessStatusCode)
      {
        var payload = await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
        return payload is not null
          ? Result.Success(payload)
          : Result.Failure<T>(new Error(
              "account.invalid_response",
              "Resposta inesperada do servidor.",
              ErrorType.ExternalFailure));
      }

      if (response.StatusCode == HttpStatusCode.Unauthorized)
      {
        return Result.Failure<T>(new Error(
          "account.unauthorized",
          "Sua sessão expirou. Entre novamente na sua conta.",
          ErrorType.Unauthorized));
      }

      if (response.StatusCode == HttpStatusCode.UnprocessableEntity)
      {
        return Result.Failure<T>(new Error(
          conflictCode,
          conflictMessage,
          ErrorType.Conflict));
      }

      if (response.StatusCode == HttpStatusCode.TooManyRequests)
      {
        return Result.Failure<T>(new Error(
          "account.rate_limited",
          "Muitas tentativas em sequência. Aguarde um instante.",
          ErrorType.RateLimit));
      }

      return Result.Failure<T>(new Error(
        unavailableCode,
        unavailableMessage,
        ErrorType.ExternalFailure));
    }
  }

  private async Task<Result<SessionJson>> PostSessionResultAsync(
    string path,
    object body,
    bool isRegister,
    CancellationToken ct) =>
    await PostSessionResultAsync(path, body, isRegister, isExternal: false, ct);

  private async Task<Result<SessionJson>> PostSessionResultAsync(
    string path,
    object body,
    bool isRegister,
    bool isExternal,
    CancellationToken ct)
  {
    using var timeoutCts = CreateTimeoutCts(ct);
    HttpResponseMessage response;
    try
    {
      response = await _http.PostAsJsonAsync(BuildUri(path), body, JsonOptions, timeoutCts.Token);
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
    {
      return Result.Failure<SessionJson>(new Error(
        "account.offline",
        "Sem conexão com o servidor no momento. Tente novamente quando estiver online.",
        ErrorType.ExternalFailure));
    }

    using (response)
    {
      if (response.IsSuccessStatusCode)
      {
        var session = await response.Content.ReadFromJsonAsync<SessionJson>(JsonOptions, ct);
        return session is not null
          ? Result.Success(session)
          : Result.Failure<SessionJson>(new Error(
              "account.invalid_response",
              "Resposta inesperada do servidor. Tente novamente.",
              ErrorType.ExternalFailure));
      }

      var problemError = await TryReadProblemErrorAsync(response, ct);
      return Result.Failure<SessionJson>(problemError ?? MapSessionError(response.StatusCode, isRegister, isExternal));
    }
  }

  private static async Task<Error?> TryReadProblemErrorAsync(HttpResponseMessage response, CancellationToken ct)
  {
    try
    {
      var raw = await response.Content.ReadAsStringAsync(ct);
      if (string.IsNullOrWhiteSpace(raw))
      {
        return null;
      }

      using var doc = JsonDocument.Parse(raw);
      var root = doc.RootElement;
      if (!root.TryGetProperty("code", out var codeEl))
      {
        return null;
      }

      var code = codeEl.GetString();
      if (string.IsNullOrWhiteSpace(code))
      {
        return null;
      }

      var message = root.TryGetProperty("title", out var titleEl) && !string.IsNullOrWhiteSpace(titleEl.GetString())
        ? titleEl.GetString()!
        : "Não foi possível concluir a autenticação.";
      var errorType = root.TryGetProperty("errorType", out var typeEl)
        && Enum.TryParse<ErrorType>(typeEl.GetString(), ignoreCase: true, out var parsed)
          ? parsed
          : ErrorType.Validation;
      return new Error(code, message, errorType);
    }
    catch (JsonException)
    {
      return null;
    }
  }

  private static Error MapSessionError(HttpStatusCode statusCode, bool isRegister, bool isExternal) => statusCode switch
  {
    HttpStatusCode.Unauthorized => new Error(
      "account.invalid_credentials",
      "E-mail ou senha incorretos.",
      ErrorType.Validation),
    HttpStatusCode.UnprocessableEntity when isRegister => new Error(
      "account.email_taken",
      "Já existe uma conta cadastrada com este e-mail.",
      ErrorType.Conflict),
    HttpStatusCode.BadRequest when isExternal => new Error(
      "account.provider_token_invalid",
      "Não foi possível validar a entrada social.",
      ErrorType.Validation),
    HttpStatusCode.BadRequest => new Error(
      "account.validation",
      isRegister
        ? "Verifique os dados informados para criar a conta."
        : "Não foi possível entrar. Verifique e-mail e senha.",
      ErrorType.Validation),
    HttpStatusCode.TooManyRequests => new Error(
      "account.rate_limited",
      "Muitas tentativas em sequência. Aguarde um instante e tente novamente.",
      ErrorType.RateLimit),
    HttpStatusCode.BadGateway when isExternal => new Error(
      "account.provider_unavailable",
      "Entrada social indisponível no momento.",
      ErrorType.ExternalFailure),
    _ => new Error(
      isExternal ? "account.provider_unavailable" : "account.unavailable",
      isExternal
        ? "Entrada social indisponível no momento."
        : isRegister
          ? "Não foi possível criar a conta no momento."
          : "Não foi possível entrar no momento.",
      ErrorType.ExternalFailure)
  };

  private Uri BuildUri(string relativeUrl) => new(_baseUri, relativeUrl);

  private static CancellationTokenSource CreateTimeoutCts(CancellationToken ct)
  {
    var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
    timeoutCts.CancelAfter(RequestTimeout);
    return timeoutCts;
  }

  private HttpRequestMessage CreateAuthenticatedRequest(HttpMethod method, string relativeUrl)
  {
    var request = new HttpRequestMessage(method, BuildUri(relativeUrl));
    if (!string.IsNullOrEmpty(_session.AccessToken))
    {
      request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _session.AccessToken);
    }

    return request;
  }
}