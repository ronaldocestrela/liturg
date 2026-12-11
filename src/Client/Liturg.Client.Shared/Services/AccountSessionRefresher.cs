using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Microsoft.Extensions.Configuration;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Coordena a renovação concorrente do access token via refresh token rotativo e encerra a sessão
/// quando o servidor rejeita o refresh token.
/// </summary>
public sealed class AccountSessionRefresher : IDisposable
{
  private static readonly TimeSpan RefreshTimeout = TimeSpan.FromSeconds(6);
  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  private readonly SemaphoreSlim _refreshLock = new(1, 1);
  private readonly IAccountSessionStore _store;
  private readonly Uri _refreshUri;

  /// <summary>
  /// Evento disparado quando a sessão é encerrada automaticamente por expiração ou revogação do refresh token.
  /// </summary>
  public event Action? SessionExpired;

  /// <summary>
  /// Inicializa o coordenador de renovação de sessão.
  /// </summary>
  /// <param name="store">Armazenamento da sessão local.</param>
  /// <param name="configuration">Configuração contendo <c>Api:BaseUrl</c>.</param>
  public AccountSessionRefresher(IAccountSessionStore store, IConfiguration configuration)
  {
    ArgumentNullException.ThrowIfNull(store);
    ArgumentNullException.ThrowIfNull(configuration);

    var baseUrl = configuration["Api:BaseUrl"]
      ?? throw new InvalidOperationException("Api:BaseUrl não configurada.");
    _store = store;
    _refreshUri = new Uri(new Uri(baseUrl.TrimEnd('/') + "/"), "conta/atualizar-token");
  }

  /// <summary>
  /// Tenta renovar o access token após uma resposta <c>401 Unauthorized</c>, serializando chamadas
  /// concorrentes para preservar a rotação do refresh token.
  /// </summary>
  /// <param name="failedAccessToken">Access token que recebeu <c>401</c>.</param>
  /// <param name="sendRawAsync">Função de envio direto ao handler interno, sem passar novamente pelo interceptor.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns><c>true</c> quando há um novo access token válido disponível; caso contrário, <c>false</c>.</returns>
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

      // Outra requisição concorrente já encerrou a sessão.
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
        Content = JsonContent.Create(new { refreshToken }, options: JsonOptions)
      };

      HttpResponseMessage response;
      try
      {
        response = await sendRawAsync(refreshRequest, timeoutCts.Token);
      }
      catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
      {
        // Falha transitória de rede ou timeout: preserva a sessão local (offline-first).
        return false;
      }

      using (response)
      {
        if (response.IsSuccessStatusCode)
        {
          SessionJson? session;
          try
          {
            session = await response.Content.ReadFromJsonAsync<SessionJson>(JsonOptions, ct);
          }
          catch (Exception ex) when (ex is JsonException or OperationCanceledException)
          {
            return false;
          }

          if (session is null
              || string.IsNullOrWhiteSpace(session.AccessToken)
              || string.IsNullOrWhiteSpace(session.RefreshToken))
          {
            return false;
          }

          await _store.UpdateAccessAsync(session.AccessToken, session.RefreshToken);
          return true;
        }

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest)
        {
          await ExpireSessionAsync();
          return false;
        }

        // Erros transitórios do servidor (429, 5xx): não limpa a sessão local.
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
      // Armazenamento indisponível (ex.: prerender); estado em memória já foi limpo.
    }

    SessionExpired?.Invoke();
  }

  /// <inheritdoc />
  public void Dispose() => _refreshLock.Dispose();
}
