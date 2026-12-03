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
  /// Favicon da marca é servido na raiz e referenciado no HTML.
  /// </summary>
  [Fact]
  public async Task Favicon_da_marca_e_servido()
  {
    var icon = await _client.GetAsync("/favicon.ico");
    Assert.Equal(HttpStatusCode.OK, icon.StatusCode);
    Assert.True(icon.Content.Headers.ContentLength > 0);
    var mediaType = icon.Content.Headers.ContentType?.MediaType ?? string.Empty;
    Assert.Contains("image", mediaType, StringComparison.OrdinalIgnoreCase);

    var png = await _client.GetAsync("/favicon-32.png");
    Assert.Equal(HttpStatusCode.OK, png.StatusCode);

    var home = await _client.GetAsync("/");
    var html = await home.Content.ReadAsStringAsync();
    Assert.Contains("rel=\"icon\"", html, StringComparison.Ordinal);
    Assert.Contains("favicon.ico", html, StringComparison.Ordinal);
    Assert.Contains("marca/icon-512.png", html, StringComparison.Ordinal);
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
  /// Service worker composto pré-cacheia a casca com URLs reais do host.
  /// </summary>
  [Fact]
  public async Task Service_worker_composes_shell_precache_from_host_assets()
  {
    var home = await _client.GetAsync("/");
    Assert.Equal(HttpStatusCode.OK, home.StatusCode);
    var homeHtml = await home.Content.ReadAsStringAsync();

    var response = await _client.GetAsync("/service-worker.js");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadAsStringAsync();

    Assert.Contains("liturg-shell-v3-", body, StringComparison.Ordinal);
    Assert.DoesNotContain("liturg-shell-v2", body, StringComparison.Ordinal);
    Assert.DoesNotContain("__LITURG_SHELL_CACHE__", body, StringComparison.Ordinal);
    Assert.DoesNotContain("__LITURG_SHELL_URLS__", body, StringComparison.Ordinal);
    Assert.Contains("cache.put", body, StringComparison.Ordinal);
    Assert.Contains("caches.match('/')", body, StringComparison.Ordinal);

    foreach (var match in ExtractAssetUrls(homeHtml))
    {
      Assert.Contains(match, body, StringComparison.Ordinal);
    }
  }

  private static IEnumerable<string> ExtractAssetUrls(string html)
  {
    const string linkNeedle = "rel=\"stylesheet\" href=\"";
    const string scriptNeedle = "<script src=\"";

    foreach (var needle in new[] { linkNeedle, scriptNeedle })
    {
      var index = 0;
      while ((index = html.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
      {
        index += needle.Length;
        var end = html.IndexOf('"', index);
        if (end < 0)
        {
          break;
        }

        var url = html[index..end];
        if (url.Contains("blazor.web", StringComparison.Ordinal)
            || (url.Contains("liturg.", StringComparison.Ordinal) && url.EndsWith(".css", StringComparison.Ordinal))
            || url.StartsWith("app.", StringComparison.Ordinal)
            || (url.Contains("Liturg.Web.", StringComparison.Ordinal) && url.EndsWith(".css", StringComparison.Ordinal))
            || url.Contains("liturgInterop.", StringComparison.Ordinal))
        {
          yield return url.StartsWith('/') ? url : "/" + url;
        }

        index = end + 1;
      }
    }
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

  /// <summary>
  /// Primeira resposta HTML expõe shell estático antes do WASM (Fase 4), sem prerender.
  /// </summary>
  [Theory]
  [InlineData("/")]
  [InlineData("/liturgia")]
  public async Task Navigation_serves_static_boot_shell_before_wasm(string path)
  {
    var response = await _client.GetAsync(path);
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadAsStringAsync();

    Assert.Contains("id=\"liturg-boot\"", body, StringComparison.Ordinal);
    Assert.Contains("Preparando a Liturgia do Dia", body, StringComparison.Ordinal);
    Assert.Contains("#FAF6EE", body, StringComparison.Ordinal);
    Assert.Contains("plus_jakarta_sans", body, StringComparison.Ordinal);
    Assert.Contains(".woff2", body, StringComparison.Ordinal);
    Assert.Contains("font/woff2", body, StringComparison.Ordinal);
    Assert.DoesNotContain(".ttf", body, StringComparison.Ordinal);
    Assert.Contains("herois/liturgia.avif", body, StringComparison.Ordinal);
    Assert.Contains("blazor.web", body, StringComparison.Ordinal);
    Assert.DoesNotContain("screen-liturgy", body, StringComparison.Ordinal);
    Assert.DoesNotContain("class=\"app-shell", body, StringComparison.Ordinal);

    var manualPreloads = CountManualPreloadLinks(body);
    Assert.Equal(2, manualPreloads);
  }

  private static int CountManualPreloadLinks(string html)
  {
    const string needle = "rel=\"preload\"";
    var count = 0;
    var index = 0;
    while ((index = html.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
    {
      count++;
      index += needle.Length;
    }

    return count;
  }
}