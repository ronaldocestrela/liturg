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
  /// Ícones PWA em PNG leves (Fase 1), sem JPEG de logo grande.
  /// </summary>
  [Fact]
  public async Task Manifest_declara_icones_png_192_512_e_maskable()
  {
    var response = await _client.GetAsync("/manifest.webmanifest");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadAsStringAsync();

    Assert.DoesNotContain("logo.jpg", body, StringComparison.Ordinal);
    Assert.Contains("icon-192.png", body, StringComparison.Ordinal);
    Assert.Contains("icon-512.png", body, StringComparison.Ordinal);
    Assert.Contains("icon-maskable-512.png", body, StringComparison.Ordinal);
    Assert.Contains("\"sizes\": \"192x192\"", body, StringComparison.Ordinal);
    Assert.Contains("\"sizes\": \"512x512\"", body, StringComparison.Ordinal);
    Assert.Contains("\"type\": \"image/png\"", body, StringComparison.Ordinal);
    Assert.Contains("\"purpose\": \"maskable\"", body, StringComparison.Ordinal);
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

  /// <summary>
  /// Interop JavaScript do cliente WASM é servido na raiz estática.
  /// </summary>
  [Fact]
  public async Task Liturg_interop_script_is_served()
  {
    var response = await _client.GetAsync("/liturgInterop.js");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadAsStringAsync();
    Assert.Contains("liturgStorage", body);
  }

  /// <summary>
  /// Tela inicial responde com HTML do app Blazor.
  /// </summary>
  [Fact]
  public async Task Home_page_returns_blazor_shell()
  {
    var response = await _client.GetAsync("/");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadAsStringAsync();
    Assert.Contains("blazor.web", body);
  }

  /// <summary>
  /// Rota da liturgia responde com HTML do app Blazor.
  /// </summary>
  [Fact]
  public async Task Liturgy_page_returns_blazor_shell()
  {
    var response = await _client.GetAsync("/liturgia");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadAsStringAsync();
    Assert.Contains("blazor.web", body);
  }
}