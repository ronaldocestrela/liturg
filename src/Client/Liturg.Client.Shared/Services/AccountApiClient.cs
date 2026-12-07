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
  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  private readonly HttpClient _http;
  private readonly IAccountSessionStore _session;

  /// <summary>
  /// Cria cliente com base URL compartilhada da API.
  /// </summary>
  public AccountApiClient(HttpClient http, IConfiguration configuration, IAccountSessionStore session)
  {
    var baseUrl = configuration["Api:BaseUrl"]
      ?? throw new InvalidOperationException("Api:BaseUrl não configurada.");
    _http = http;
    _http.Timeout = TimeSpan.FromSeconds(6);
    _http.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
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
  /// Entrada social (id token).
  /// </summary>
  public async Task<SessionJson?> SignInExternalAsync(string provider, string idToken, CancellationToken ct)
  {
    var result = await PostSessionResultAsync($"conta/entrar/{provider}", new { idToken }, isRegister: false, ct);
    return result.IsSuccess ? result.Value : null;
  }

  /// <summary>
  /// Lê favoritos.
  /// </summary>
  public async Task<FavoritesJson?> GetFavoritesAsync(CancellationToken ct)
  {
    using var request = CreateAuthenticatedRequest(HttpMethod.Get, "conta/favoritos");
    var response = await _http.SendAsync(request, ct);
    return response.IsSuccessStatusCode
      ? await response.Content.ReadFromJsonAsync<FavoritesJson>(JsonOptions, ct)
      : null;
  }

  /// <summary>
  /// Grava favoritos.
  /// </summary>
  public async Task<HttpResponseMessage> PutFavoritesAsync(
    long version,
    IReadOnlyList<string> prayerIds,
    CancellationToken ct)
  {
    using var request = CreateAuthenticatedRequest(HttpMethod.Put, "conta/favoritos");
    request.Content = JsonContent.Create(new { version, prayerIds }, options: JsonOptions);
    return await _http.SendAsync(request, ct);
  }

  /// <summary>
  /// Grava preferências.
  /// </summary>
  public async Task<HttpResponseMessage> PutPreferencesAsync(
    long version,
    string appearance,
    decimal readingScale,
    CancellationToken ct)
  {
    using var request = CreateAuthenticatedRequest(HttpMethod.Put, "conta/preferencias");
    request.Content = JsonContent.Create(new { version, appearance, readingScale }, options: JsonOptions);
    return await _http.SendAsync(request, ct);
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
    using var request = CreateAuthenticatedRequest(
      HttpMethod.Put,
      $"conta/terco/{tipo}/{conjunto}/progresso");
    request.Content = JsonContent.Create(new { version, stepIndex, isCompleted }, options: JsonOptions);
    return await _http.SendAsync(request, ct);
  }

  private async Task<Result<SessionJson>> PostSessionResultAsync(
    string path,
    object body,
    bool isRegister,
    CancellationToken ct)
  {
    HttpResponseMessage response;
    try
    {
      response = await _http.PostAsJsonAsync(path, body, JsonOptions, ct);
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

      return Result.Failure<SessionJson>(MapSessionError(response.StatusCode, isRegister));
    }
  }

  private static Error MapSessionError(HttpStatusCode statusCode, bool isRegister) => statusCode switch
  {
    HttpStatusCode.Unauthorized => new Error(
      "account.invalid_credentials",
      "E-mail ou senha incorretos.",
      ErrorType.Validation),
    HttpStatusCode.UnprocessableEntity when isRegister => new Error(
      "account.email_taken",
      "Já existe uma conta cadastrada com este e-mail.",
      ErrorType.Conflict),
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
    _ => new Error(
      "account.unavailable",
      isRegister
        ? "Não foi possível criar a conta no momento."
        : "Não foi possível entrar no momento.",
      ErrorType.ExternalFailure)
  };

  private HttpRequestMessage CreateAuthenticatedRequest(HttpMethod method, string relativeUrl)
  {
    var request = new HttpRequestMessage(method, relativeUrl);
    if (!string.IsNullOrEmpty(_session.AccessToken))
    {
      request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _session.AccessToken);
    }

    return request;
  }
}