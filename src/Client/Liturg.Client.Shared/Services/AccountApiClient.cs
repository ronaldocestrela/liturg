using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Liturg.Client.Shared.ApiContracts;
using Liturg.Client.Shared.Abstractions;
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
  /// Cadastro.
  /// </summary>
  public Task<SessionJson?> RegisterAsync(string email, string password, string displayName, CancellationToken ct) =>
    PostSessionAsync("conta/cadastro", new { email, password, displayName }, ct);

  /// <summary>
  /// Entrada por senha.
  /// </summary>
  public Task<SessionJson?> SignInAsync(string email, string password, CancellationToken ct) =>
    PostSessionAsync("conta/entrar", new { email, password }, ct);

  /// <summary>
  /// Refresh.
  /// </summary>
  public async Task<SessionJson?> RefreshAsync(string refreshToken, CancellationToken ct)
  {
    try
    {
      return await PostSessionAsync("conta/atualizar-token", new { refreshToken }, ct);
    }
    catch
    {
      return null;
    }
  }

  /// <summary>
  /// Entrada social (id token).
  /// </summary>
  public Task<SessionJson?> SignInExternalAsync(string provider, string idToken, CancellationToken ct) =>
    PostSessionAsync($"conta/entrar/{provider}", new { idToken }, ct);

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

  private async Task<SessionJson?> PostSessionAsync(string path, object body, CancellationToken ct)
  {
    var response = await _http.PostAsJsonAsync(path, body, JsonOptions, ct);
    if (!response.IsSuccessStatusCode)
    {
      return null;
    }

    return await response.Content.ReadFromJsonAsync<SessionJson>(JsonOptions, ct);
  }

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