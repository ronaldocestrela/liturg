using System.Net;
using System.Net.Http.Headers;
using Liturg.Client.Shared.Abstractions;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Handler HTTP que intercepta respostas <c>401 Unauthorized</c> em requisições autenticadas com Bearer,
/// tenta renovar o token via <see cref="AccountSessionRefresher"/> e reenvia a requisição original;
/// caso o refresh falhe por expiração/revogação, a sessão é encerrada automaticamente.
/// </summary>
public sealed class AuthenticatedHttpMessageHandler : DelegatingHandler
{
  private readonly IAccountSessionStore _session;
  private readonly AccountSessionRefresher _refresher;

  /// <summary>
  /// Cria o handler com o <see cref="HttpMessageHandler"/> interno padrão.
  /// </summary>
  /// <param name="session">Armazenamento da sessão local.</param>
  /// <param name="refresher">Coordenador de renovação e expiração de sessão.</param>
  public AuthenticatedHttpMessageHandler(
    IAccountSessionStore session,
    AccountSessionRefresher refresher)
    : this(session, refresher, new HttpClientHandler())
  {
  }

  /// <summary>
  /// Cria o handler encapsulando um <see cref="HttpMessageHandler"/> interno explícito.
  /// </summary>
  /// <param name="session">Armazenamento da sessão local.</param>
  /// <param name="refresher">Coordenador de renovação e expiração de sessão.</param>
  /// <param name="innerHandler">Handler HTTP subjacente.</param>
  public AuthenticatedHttpMessageHandler(
    IAccountSessionStore session,
    AccountSessionRefresher refresher,
    HttpMessageHandler innerHandler)
    : base(innerHandler)
  {
    ArgumentNullException.ThrowIfNull(session);
    ArgumentNullException.ThrowIfNull(refresher);

    _session = session;
    _refresher = refresher;
  }

  /// <inheritdoc />
  protected override async Task<HttpResponseMessage> SendAsync(
    HttpRequestMessage request,
    CancellationToken cancellationToken)
  {
    var authHeader = request.Headers.Authorization;
    var isBearer = authHeader is not null
      && string.Equals(authHeader.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
      && !string.IsNullOrEmpty(authHeader.Parameter);

    if (!isBearer)
    {
      return await base.SendAsync(request, cancellationToken);
    }

    byte[]? bufferedBody = null;
    KeyValuePair<string, IEnumerable<string>>[]? contentHeaders = null;
    if (request.Content is not null)
    {
      bufferedBody = await request.Content.ReadAsByteArrayAsync(cancellationToken);
      contentHeaders = request.Content.Headers.ToArray();
    }

    var response = await base.SendAsync(request, cancellationToken);
    if (response.StatusCode != HttpStatusCode.Unauthorized)
    {
      return response;
    }

    var refreshed = await _refresher.TryRefreshAsync(
      authHeader!.Parameter!,
      SendRawAsync,
      cancellationToken);

    if (!refreshed || string.IsNullOrEmpty(_session.AccessToken))
    {
      return response;
    }

    response.Dispose();

    using var retryRequest = CloneWithNewToken(request, bufferedBody, contentHeaders, _session.AccessToken);
    return await base.SendAsync(retryRequest, cancellationToken);
  }

  private Task<HttpResponseMessage> SendRawAsync(
    HttpRequestMessage request,
    CancellationToken cancellationToken) =>
    base.SendAsync(request, cancellationToken);

  private static HttpRequestMessage CloneWithNewToken(
    HttpRequestMessage original,
    byte[]? bufferedBody,
    KeyValuePair<string, IEnumerable<string>>[]? contentHeaders,
    string newAccessToken)
  {
    var clone = new HttpRequestMessage(original.Method, original.RequestUri)
    {
      Version = original.Version,
      VersionPolicy = original.VersionPolicy
    };

    foreach (var header in original.Headers)
    {
      if (string.Equals(header.Key, "Authorization", StringComparison.OrdinalIgnoreCase))
      {
        continue;
      }

      clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
    }

    clone.Headers.Authorization = new AuthenticationHeaderValue("Bearer", newAccessToken);

    var targetOptions = (IDictionary<string, object?>)clone.Options;
    foreach (var option in original.Options)
    {
      targetOptions.TryAdd(option.Key, option.Value);
    }

    if (bufferedBody is not null)
    {
      var content = new ByteArrayContent(bufferedBody);
      if (contentHeaders is not null)
      {
        foreach (var header in contentHeaders)
        {
          content.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }
      }

      clone.Content = content;
    }

    return clone;
  }
}
