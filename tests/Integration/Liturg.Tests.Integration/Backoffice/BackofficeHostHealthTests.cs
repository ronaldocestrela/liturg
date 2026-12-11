extern alias BackofficeApp;

using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using BackofficeMarker = BackofficeApp::Liturg.Backoffice.BackofficeProgramMarker;

namespace Liturg.Tests.Integration.Backoffice;

/// <summary>
/// Testes de integração de saúde e endurecimento HTTP do host web <c>Liturg.Backoffice</c> (ADR-0047).
/// </summary>
public sealed class BackofficeHostHealthTests : IClassFixture<WebApplicationFactory<BackofficeMarker>>
{
  private readonly WebApplicationFactory<BackofficeMarker> _factory;

  /// <summary>
  /// Inicializa a suíte com o host de testes do <c>Liturg.Backoffice</c>.
  /// </summary>
  public BackofficeHostHealthTests(WebApplicationFactory<BackofficeMarker> factory)
  {
    _factory = factory;
  }

  /// <summary>
  /// Garante que <c>GET /health</c> responde 200 OK com payload esperado e cabeçalho <c>X-Robots-Tag: noindex, nofollow</c>.
  /// </summary>
  [Fact]
  public async Task Health_endpoint_returns_ok_and_noindex_header()
  {
    using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
    {
      AllowAutoRedirect = false
    });

    using var response = await client.GetAsync("/health");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.True(response.Headers.TryGetValues("X-Robots-Tag", out var robotsValues));
    Assert.Contains("noindex, nofollow", robotsValues);

    var payload = await response.Content.ReadFromJsonAsync<HealthPayload>();
    Assert.NotNull(payload);
    Assert.Equal("ok", payload!.Status);
  }

  private sealed record HealthPayload(string Status);
}
