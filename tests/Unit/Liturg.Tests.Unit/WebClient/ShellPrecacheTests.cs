using Liturg.Web.Pwa;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Lista de pré-cache da casca PWA derivada do manifesto de estáticos.
/// </summary>
public sealed class ShellPrecacheTests
{
  private const string SampleEndpoints = """
    {
      "Endpoints": [
        {
          "Route": "_content/Liturg.UI.Razor/liturg.abc12345.css",
          "Selectors": [],
          "ResponseHeaders": [{ "Name": "Cache-Control", "Value": "max-age=31536000, immutable" }],
          "EndpointProperties": [
            { "Name": "fingerprint", "Value": "abc12345" },
            { "Name": "label", "Value": "_content/Liturg.UI.Razor/liturg.css" }
          ]
        },
        {
          "Route": "_content/Liturg.UI.Razor/liturg.abc12345.css",
          "Selectors": [{ "Name": "Content-Encoding", "Value": "gzip" }],
          "EndpointProperties": [
            { "Name": "fingerprint", "Value": "abc12345" },
            { "Name": "label", "Value": "_content/Liturg.UI.Razor/liturg.css" }
          ]
        },
        {
          "Route": "_content/Liturg.UI.Razor/fonts/plus_jakarta_sans.ff001122.woff2",
          "Selectors": [],
          "EndpointProperties": [
            { "Name": "fingerprint", "Value": "ff001122" },
            { "Name": "label", "Value": "_content/Liturg.UI.Razor/fonts/plus_jakarta_sans.woff2" }
          ]
        },
        {
          "Route": "_content/Liturg.UI.Razor/fonts/cormorant_garamond.aa998877.woff2",
          "Selectors": [],
          "EndpointProperties": [
            { "Name": "fingerprint", "Value": "aa998877" },
            { "Name": "label", "Value": "_content/Liturg.UI.Razor/fonts/cormorant_garamond.woff2" }
          ]
        },
        {
          "Route": "_framework/dotnet.wasm",
          "Selectors": [],
          "EndpointProperties": [{ "Name": "label", "Value": "_framework/dotnet.wasm" }]
        },
        {
          "Route": "liturgia/data.json",
          "Selectors": [],
          "EndpointProperties": []
        },
        {
          "Route": "_content/Liturg.UI.Razor/herois/liturgia.avif",
          "Selectors": [],
          "EndpointProperties": []
        }
      ]
    }
    """;

  /// <summary>
  /// Inclui CSS e fontes WOFF2 com fingerprint; exclui gzip, wasm e rotas de produto.
  /// </summary>
  [Fact]
  public void Build_from_sample_includes_fingerprinted_css_and_fonts()
  {
    var manifest = ShellPrecache.BuildFromEndpointsJson(SampleEndpoints);

    Assert.Contains("/_content/Liturg.UI.Razor/liturg.abc12345.css", manifest.Urls);
    Assert.Contains("/_content/Liturg.UI.Razor/fonts/plus_jakarta_sans.ff001122.woff2", manifest.Urls);
    Assert.Contains("/_content/Liturg.UI.Razor/fonts/cormorant_garamond.aa998877.woff2", manifest.Urls);
    Assert.DoesNotContain(manifest.Urls, u => u.Contains(".ttf", StringComparison.Ordinal));
    Assert.DoesNotContain(manifest.Urls, u => u.Contains(".gz", StringComparison.Ordinal));
    Assert.DoesNotContain(manifest.Urls, u => u.Contains(".wasm", StringComparison.Ordinal));
    Assert.DoesNotContain(manifest.Urls, u => u.StartsWith("/liturgia", StringComparison.Ordinal));
    Assert.Contains("/_content/Liturg.UI.Razor/herois/liturgia.avif", manifest.Urls);
    Assert.Contains("/", manifest.Urls);
  }

  /// <summary>
  /// Fingerprints diferentes geram nomes de cache distintos.
  /// </summary>
  [Fact]
  public void Build_changes_cache_name_when_fingerprint_changes()
  {
    var manifestA = ShellPrecache.BuildFromEndpointsJson(SampleEndpoints);

    var sampleB = SampleEndpoints.Replace("abc12345", "zzz99999", StringComparison.Ordinal);
    var manifestB = ShellPrecache.BuildFromEndpointsJson(sampleB);

    Assert.StartsWith("liturg-shell-v3-", manifestA.CacheName, StringComparison.Ordinal);
    Assert.StartsWith("liturg-shell-v3-", manifestB.CacheName, StringComparison.Ordinal);
    Assert.NotEqual(manifestA.CacheName, manifestB.CacheName);
  }

  /// <summary>
  /// Mesma lista de URLs produz o mesmo nome de cache.
  /// </summary>
  [Fact]
  public void Build_is_stable_for_identical_endpoints()
  {
    var first = ShellPrecache.BuildFromEndpointsJson(SampleEndpoints);
    var second = ShellPrecache.BuildFromEndpointsJson(SampleEndpoints);
    Assert.Equal(first.CacheName, second.CacheName);
    Assert.Equal(first.Urls, second.Urls);
  }

  /// <summary>
  /// Manifesto publicado do host contém os rótulos obrigatórios da casca.
  /// </summary>
  [Fact]
  public void Build_from_published_manifest_includes_shell_assets()
  {
    var path = Path.Combine(
      Path.GetDirectoryName(typeof(Liturg.Web.Program).Assembly.Location)!,
      "Liturg.Web.staticwebassets.endpoints.json");

    Assert.True(File.Exists(path), $"Manifesto esperado em {path}");

    var manifest = ShellPrecache.BuildFromFile(path);

    Assert.Contains(manifest.Urls, u => u.Contains("liturg.", StringComparison.Ordinal) && u.EndsWith(".css", StringComparison.Ordinal));
    Assert.Contains(manifest.Urls, u => u.StartsWith("/app.", StringComparison.Ordinal) && u.EndsWith(".css", StringComparison.Ordinal));
    Assert.Contains("/manifest.webmanifest", manifest.Urls);
    Assert.Contains("/cookie-notice.js", manifest.Urls);
    Assert.Contains("/register-service-worker.js", manifest.Urls);
    Assert.Contains(manifest.Urls, u => u.Contains("blazor.web.", StringComparison.Ordinal) && u.EndsWith(".js", StringComparison.Ordinal));
    Assert.Contains(manifest.Urls, u => u.Contains("liturgInterop.", StringComparison.Ordinal) && u.EndsWith(".js", StringComparison.Ordinal));
    Assert.DoesNotContain(manifest.Urls, u => u.Equals("/service-worker.js", StringComparison.Ordinal));
    Assert.Contains("/_content/Liturg.UI.Razor/herois/liturgia.avif", manifest.Urls);
    Assert.Contains(manifest.Urls, u => u.Contains("plus_jakarta_sans", StringComparison.Ordinal) && u.EndsWith(".woff2", StringComparison.Ordinal));
    Assert.DoesNotContain(manifest.Urls, u => u.Contains(".ttf", StringComparison.Ordinal));
  }
}