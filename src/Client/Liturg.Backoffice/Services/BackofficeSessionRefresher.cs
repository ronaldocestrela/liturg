using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Liturg.Backoffice.Contracts;

namespace Liturg.Backoffice.Services;

/// <summary>
/// Coordena a renovação concorrente do JWT administrativo via <c>POST /api/v1/admin/auth/refresh</c>,
/// garantindo rotação segura do refresh token e encerramento automático da sessão quando revogado ou expirado.
/// </summary>
public sealed class BackofficeSessionRefresher : IDisposable
{
  private static readonly TimeSpan RefreshTimeout = TimeSpan.FromSeconds(10);
  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  private readonly SemaphoreSlim _refreshLock = new(1, 1);
  private readonly IBackofficeSessionStore _store;
  private readonly Uri _refreshUri;

  /// <summary>
  /// Evento disparado quando a sessão administrativa é encerrada por expiração, suspensão ou revogação.
  /// </summary>
  public event Action? SessionExpired;

  /// <summary>
  /// Inicializa o coordenador de renovação de sessão do Backoffice.
  /// </summary>
  /// <param name="store">Armazenamento escopado da sessão administrativa.</param>
  /// <param name="configuration">Configuração contendo <c>Api:BaseUrl</c>.</param>
  public BackofficeSessionRefresher(IBackofficeSessionStore store, IConfiguration configuration)
  {
    ArgumentNullException.ThrowIfNull(store);
    ArgumentNullException.ThrowIfNull(configuration);

    var baseUrl = configuration["Api:BaseUrl"] ?? "http://localhost:5001";
    _store = store;
    _refreshUri = new Uri(new Uri(baseUrl.TrimEnd('/') + "/"), "api/v1/admin/auth/refresh");
  }

  /// <summary>
  /// Tenta renovar o access token após uma resposta <c>401 Unauthorized</c>, serializando chamadas concorrentes.
  /// </summary>
  /// <param name="failedAccessToken">Access token que recebeu <c>401</c>.</param>
  /// <param name="sendRawAsync">Função de envio direto ao handler interno, sem passar novamente pelo interceptor.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns><c>true</c> quando um novo access token válido foi obtido; caso contrário, <c>false</c>.</returns>
  public async Task<bool> TryRefreshAsync(
    string failedAccessToken,
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> sendRawAsync,
    CancellationToken ct)
  {
    ArgumentNullException.ThrowIfNull(sendRawAsync);

    try
    {
      await _refreshLock.WaitAsync(ct);
    }
    catch (OperationCanceledException)
    {
      return false;
    }

    try
    {
      // Outra requisição concorrente já renovou o token com sucesso.
      if (_store.IsAuthenticated
          && !string.IsNullOrEmpty(_store.AccessToken)
          && !string.Equals(_store.AccessToken, failedAccessToken, StringComparison.Ordinal))
      {
        return true;
      }

      if (!_store.IsAuthenticated)
      {
        return false;
      }

      var refreshToken = _store.RefreshToken;
      if (string.IsNullOrWhiteSpace(refreshToken))
      {
        await ExpireSessionAsync();
        return false;
      }

      using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
      timeoutCts.CancelAfter(RefreshTimeout);

      using var refreshRequest = new HttpRequestMessage(HttpMethod.Post, _refreshUri)
      {
        Content = JsonContent.Create(new BackofficeRefreshRequest(refreshToken), options: JsonOptions)
      };

      HttpResponseMessage response;
      try
      {
        response = await sendRawAsync(refreshRequest, timeoutCts.Token);
      }
      catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
      {
        return false;
      }

      using (response)
      {
        if (response.IsSuccessStatusCode)
        {
          BackofficeSessionModel? session;
          try
          {
            session = await response.Content.ReadFromJsonAsync<BackofficeSessionModel>(JsonOptions, ct);
          }
          catch (Exception ex) when (ex is JsonException or OperationCanceledException)
          {
            return false;
          }

          if (session is null
              || string.IsNullOrWhiteSpace(session.AccessToken)
              || string.IsNullOrWhiteSpace(session.RefreshToken)
              || session.Operator is null)
          {
            return false;
          }

          await _store.SaveAsync(session, ct);
          return true;
        }

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.BadRequest)
        {
          await ExpireSessionAsync();
          return false;
        }

        return false;
      }
    }
    finally
    {
      _refreshLock.Release();
    }
  }

  private async Task ExpireSessionAsync()
  {
    try
    {
      await _store.ClearAsync();
    }
    catch (InvalidOperationException)
    {
      // Armazenamento indisponível durante prerender.
    }

    SessionExpired?.Invoke();
  }

  /// <inheritdoc />
  public void Dispose() => _refreshLock.Dispose();
}
