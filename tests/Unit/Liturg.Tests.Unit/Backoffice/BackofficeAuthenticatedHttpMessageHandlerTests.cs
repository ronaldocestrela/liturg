using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Liturg.Backoffice.Contracts;
using Liturg.Backoffice.Services;
using Microsoft.Extensions.Configuration;

namespace Liturg.Tests.Unit.Backoffice;

/// <summary>
/// Testes unitários do <see cref="BackofficeAuthenticatedHttpMessageHandler"/> e do <see cref="BackofficeSessionRefresher"/>.
/// </summary>
public sealed class BackofficeAuthenticatedHttpMessageHandlerTests
{
  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  [Fact]
  public async Task Intercepta_401_renova_token_uma_unica_vez_em_chamadas_concorrentes_e_reenvia_com_novo_bearer()
  {
    var op = new BackofficeOperatorModel(Guid.NewGuid(), "admin@liturg.app", "Admin", "Admin");
    var store = new BackofficeApiClientTests.InMemoryBackofficeSessionStore();
    store.Set(new BackofficeSessionModel("expired-jwt", "refresh-1", 900, op));

    var refreshCalls = 0;
    var inner = new BackofficeApiClientTests.StubHttpMessageHandler(async (req, ct) =>
    {
      if (req.RequestUri!.AbsolutePath.EndsWith("/api/v1/admin/auth/refresh", StringComparison.Ordinal))
      {
        Interlocked.Increment(ref refreshCalls);
        await Task.Delay(30, ct);
        var renewed = new BackofficeSessionModel("fresh-jwt", "refresh-2", 900, op);
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
          Content = new StringContent(JsonSerializer.Serialize(renewed, JsonOptions), Encoding.UTF8, "application/json")
        };
      }

      if (req.Headers.Authorization?.Parameter == "expired-jwt")
      {
        return new HttpResponseMessage(HttpStatusCode.Unauthorized);
      }

      Assert.Equal("fresh-jwt", req.Headers.Authorization?.Parameter);
      return new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent("{\"ok\":true}", Encoding.UTF8, "application/json")
      };
    });

    var config = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = "http://localhost:5001" })
      .Build();

    using var refresher = new BackofficeSessionRefresher(store, config);
    using var handler = new BackofficeAuthenticatedHttpMessageHandler(store, refresher, inner);
    using var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5001/") };

    Task<HttpResponseMessage> CallProtectedAsync()
    {
      var req = new HttpRequestMessage(HttpMethod.Get, "api/v1/admin/llm/overview");
      req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "expired-jwt");
      return http.SendAsync(req);
    }

    var responses = await Task.WhenAll(CallProtectedAsync(), CallProtectedAsync(), CallProtectedAsync());

    Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
    Assert.Equal(1, refreshCalls);
    Assert.Equal("fresh-jwt", store.AccessToken);
    Assert.Equal("refresh-2", store.RefreshToken);
  }

  [Fact]
  public async Task Refresh_rejeitado_com_403_encerra_sessao_e_dispara_SessionExpired()
  {
    var op = new BackofficeOperatorModel(Guid.NewGuid(), "suspenso@liturg.app", "Operador", "Support");
    var store = new BackofficeApiClientTests.InMemoryBackofficeSessionStore();
    store.Set(new BackofficeSessionModel("expired-jwt", "refresh-revoked", 900, op));

    var inner = new BackofficeApiClientTests.StubHttpMessageHandler((req, _) =>
    {
      if (req.RequestUri!.AbsolutePath.EndsWith("/api/v1/admin/auth/refresh", StringComparison.Ordinal))
      {
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden));
      }

      return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
    });

    var config = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = "http://localhost:5001" })
      .Build();

    var expiredRaised = false;
    using var refresher = new BackofficeSessionRefresher(store, config);
    refresher.SessionExpired += () => expiredRaised = true;

    using var handler = new BackofficeAuthenticatedHttpMessageHandler(store, refresher, inner);
    using var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5001/") };

    using var req = new HttpRequestMessage(HttpMethod.Get, "api/v1/admin/auth/me");
    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "expired-jwt");
    using var response = await http.SendAsync(req);

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    Assert.False(store.IsAuthenticated);
    Assert.True(expiredRaised);
  }
}
