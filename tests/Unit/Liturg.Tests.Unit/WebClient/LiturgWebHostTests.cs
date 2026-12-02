using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Contrato estático do host Blazor Web/PWA.
/// </summary>
public sealed class LiturgWebHostTests : IClassFixture<WebApplicationFactory<Liturg.Web.Program>>
{
  private readonly HttpClient _client;

  /// <summary>
  /// Cria o cliente contra o host Web.
  /// </summary>
  public LiturgWebHostTests(WebApplicationFactory<Liturg.Web.Program> factory) =>
    _client = factory.CreateClient();

  /// <summary>
  /// Manifesto PWA expõe nome LITURG.
  /// </summary>
  [Fact]
  public async Task Manifest_exposes_liturg_name()
  {
    var response = await _client.GetAsync("/manifest.webmanifest");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadAsStringAsync();
    Assert.Contains("\"name\": \"LITURG\"", body);
  }

  /// <summary>
  /// Service worker é servido.
  /// </summary>
  [Fact]
  public async Task Service_worker_is_served()
  {
    var response = await _client.GetAsync("/service-worker.js");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
  }
}