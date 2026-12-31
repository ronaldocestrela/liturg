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

  /// <summary>
  /// Primeira resposta HTML inclui meta tags SEO, Open Graph, Twitter Card, canonical e JSON-LD.
  /// </summary>
  [Theory]
  [InlineData("/", "LITURG — Liturgia Diária, Terços e Orações", "website")]
  [InlineData("/liturgia", "LITURG — Liturgia Diária", "website")]
  [InlineData("/tercos", "LITURG — Terços Guiados", "website")]
  [InlineData("/oracoes", "LITURG — Orações Tradicionais", "website")]
  [InlineData("/oracoes/pai_nosso", "LITURG — Pai-Nosso", "article")]
  public async Task Public_routes_render_ssr_meta_tags_and_social_cards(
    string path,
    string expectedTitle,
    string expectedOgType)
  {
    var response = await _client.GetAsync(path);
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var html = await response.Content.ReadAsStringAsync();
    var decoded = WebUtility.HtmlDecode(html);

    Assert.Equal(1, CountOccurrences(html, "<title>"));
    Assert.Contains($"<title>{expectedTitle}</title>", decoded, StringComparison.Ordinal);
    Assert.Contains("name=\"description\"", html, StringComparison.Ordinal);
    Assert.Contains("name=\"robots\" content=\"index, follow\"", html, StringComparison.Ordinal);
    Assert.Contains("rel=\"canonical\"", html, StringComparison.Ordinal);
    Assert.Contains("property=\"og:site_name\" content=\"LITURG\"", html, StringComparison.Ordinal);
    Assert.Contains("property=\"og:locale\" content=\"pt_BR\"", html, StringComparison.Ordinal);
    Assert.Contains($"property=\"og:type\" content=\"{expectedOgType}\"", html, StringComparison.Ordinal);
    Assert.Contains($"property=\"og:title\" content=\"{expectedTitle}\"", decoded, StringComparison.Ordinal);
    Assert.Contains("property=\"og:image\" content=\"http", html, StringComparison.Ordinal);
    Assert.Contains("/og-cover.jpg\"", html, StringComparison.Ordinal);
    Assert.Contains("name=\"twitter:card\" content=\"summary_large_image\"", html, StringComparison.Ordinal);
    Assert.Contains("type=\"application/ld+json\"", html, StringComparison.Ordinal);
  }

  /// <summary>
  /// Rotas internas e de erro emitem robots noindex e título único.
  /// </summary>
  [Theory]
  [InlineData("/conta")]
  [InlineData("/preview")]
  [InlineData("/not-found")]
  public async Task Internal_and_not_found_routes_emit_noindex_and_single_title(string path)
  {
    var response = await _client.GetAsync(path);
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var html = await response.Content.ReadAsStringAsync();

    Assert.Equal(1, CountOccurrences(html, "<title>"));
    Assert.Contains("name=\"robots\" content=\"noindex, nofollow\"", html, StringComparison.Ordinal);
  }

  /// <summary>
  /// Páginas legais (/termos e /privacidade) renderizam conteúdo completo via SSR sem depender de WASM (verificação Google OAuth e crawlers).
  /// </summary>
  [Theory]
  [InlineData("/termos", "Termos de Serviço", "1. Sobre o serviço", "/privacidade")]
  [InlineData("/privacidade", "Política de Privacidade", "Google API Services User Data Policy", "/termos")]
  public async Task Legal_routes_render_full_ssr_content_without_wasm(
    string path,
    string expectedHeading,
    string expectedSectionText,
    string expectedCrossLink)
  {
    var response = await _client.GetAsync(path);
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var html = await response.Content.ReadAsStringAsync();
    var decoded = WebUtility.HtmlDecode(html);

    Assert.Equal(1, CountOccurrences(html, "<title>"));
    Assert.Contains("name=\"robots\" content=\"index, follow\"", html, StringComparison.Ordinal);
    Assert.Contains("class=\"liturg-host-page\"", html, StringComparison.Ordinal);
    Assert.Contains($"<h1 class=\"prayer-detail-title display-small\">{expectedHeading}</h1>", decoded, StringComparison.Ordinal);
    Assert.Contains(expectedSectionText, decoded, StringComparison.Ordinal);
    Assert.Contains($"href=\"{expectedCrossLink}\"", html, StringComparison.Ordinal);
  }

  /// <summary>
  /// Capa Open Graph é servida como JPEG válido na raiz.
  /// </summary>
  [Fact]
  public async Task Og_cover_image_is_served_as_jpeg()
  {
    var response = await _client.GetAsync("/og-cover.jpg");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.True(response.Content.Headers.ContentLength > 0);
    Assert.Equal("image/jpeg", response.Content.Headers.ContentType?.MediaType);
  }

  /// <summary>
  /// Arquivo robots.txt bloqueia rotas internas e referencia o sitemap.
  /// </summary>
  [Fact]
  public async Task Robots_txt_is_served_with_expected_directives()
  {
    var response = await _client.GetAsync("/robots.txt");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadAsStringAsync();

    Assert.Contains("User-agent: *", body, StringComparison.Ordinal);
    Assert.Contains("Disallow: /conta", body, StringComparison.Ordinal);
    Assert.Contains("Disallow: /preview", body, StringComparison.Ordinal);
    Assert.Contains("Disallow: /Error", body, StringComparison.Ordinal);
    Assert.Contains("Disallow: /not-found", body, StringComparison.Ordinal);
    Assert.Contains("Sitemap:", body, StringComparison.Ordinal);
  }

  /// <summary>
  /// Endpoint sitemap.xml lista rotas públicas, terços e orações do catálogo.
  /// </summary>
  [Fact]
  public async Task Sitemap_xml_lists_public_routes_and_catalog_entries()
  {
    var response = await _client.GetAsync("/sitemap.xml");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.Equal("application/xml", response.Content.Headers.ContentType?.MediaType);
    var body = await response.Content.ReadAsStringAsync();

    Assert.Contains("<urlset", body, StringComparison.Ordinal);
    Assert.Contains("/liturgia</loc>", body, StringComparison.Ordinal);
    Assert.Contains("/tercos/SANTO_TERCO</loc>", body, StringComparison.Ordinal);
    Assert.Contains("/oracoes/pai_nosso</loc>", body, StringComparison.Ordinal);
    Assert.Contains("/sobre</loc>", body, StringComparison.Ordinal);
    Assert.Contains("/contato</loc>", body, StringComparison.Ordinal);
    Assert.DoesNotContain("/preview", body, StringComparison.Ordinal);
  }

  /// <summary>
  /// Garante que ads.txt e app-ads.txt são servidos com o Publisher ID oficial (ADR-0058).
  /// </summary>
  [Theory]
  [InlineData("/ads.txt")]
  [InlineData("/app-ads.txt")]
  public async Task Ads_txt_and_app_ads_txt_are_served_with_publisher_id(string path)
  {
    var response = await _client.GetAsync(path);
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadAsStringAsync();

    Assert.Contains("google.com, pub-6538169713515319, DIRECT, f08c47fec0942fa0", body, StringComparison.Ordinal);
  }

  /// <summary>
  /// Garante que páginas institucionais /sobre e /contato respondem em SSR com conteúdo real e sem slots de anúncio.
  /// </summary>
  [Theory]
  [InlineData("/sobre", "Sobre o LITURG")]
  [InlineData("/contato", "contato@liturg.app")]
  public async Task Institutional_pages_render_ssr_content_without_ads(string path, string expectedText)
  {
    var response = await _client.GetAsync(path);
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    Assert.Contains(expectedText, body, StringComparison.Ordinal);
    Assert.DoesNotContain("liturg-ad-slot", body, StringComparison.Ordinal);
  }

  /// <summary>
  /// Garante que rotas públicas entregam conteúdo semântico SSR inicial (#liturg-ssr-shell) com links institucionais
  /// para conformidade com a Política Google AdSense 10502938 (ADR-0058).
  /// </summary>
  [Theory]
  [InlineData("/", "Liturgia Diária")]
  [InlineData("/oracoes", "Orações Católicas Tradicionais")]
  [InlineData("/oracoes/pai_nosso", "Pai-Nosso")]
  [InlineData("/tercos", "Santo Terço")]
  [InlineData("/biblia", "Desafio da Bíblia")]
  public async Task Public_editorial_routes_emit_semantic_ssr_fallback_content(string path, string expectedSnippet)
  {
    var response = await _client.GetAsync(path);
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    Assert.Contains("id=\"liturg-ssr-shell\"", body, StringComparison.Ordinal);
    Assert.Contains(expectedSnippet, body, StringComparison.Ordinal);
    Assert.Contains("href=\"/sobre\"", body, StringComparison.Ordinal);
    Assert.Contains("href=\"/contato\"", body, StringComparison.Ordinal);
    Assert.Contains("href=\"/privacidade\"", body, StringComparison.Ordinal);
    Assert.Contains("href=\"/termos\"", body, StringComparison.Ordinal);
  }

  private static int CountManualPreloadLinks(string html) =>
    CountOccurrences(html, "rel=\"preload\"");

  private static int CountOccurrences(string text, string needle)
  {
    var count = 0;
    var index = 0;
    while ((index = text.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
    {
      count++;
      index += needle.Length;
    }

    return count;
  }
}