using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Liturg.Web.Pwa;

/// <summary>
/// Monta o nome do cache e a lista de URLs da casca PWA a partir do manifesto de estáticos.
/// </summary>
public sealed record ShellPrecacheManifest(string CacheName, IReadOnlyList<string> Urls);

/// <summary>
/// Seleciona URLs com fingerprint e caminhos fixos necessários ao pré-cache do service worker.
/// </summary>
public static class ShellPrecache
{
  private const string CachePrefix = "liturg-shell-v3-";

  private static readonly string[] FingerprintedLabels =
  [
    "_content/Liturg.UI.Razor/liturg.css",
    "_content/Liturg.UI.Razor/fonts/cormorant_garamond.woff2",
    "_content/Liturg.UI.Razor/fonts/plus_jakarta_sans.woff2",
    "app.css",
    "Liturg.Web.styles.css",
    "_framework/blazor.web.js",
    "liturgInterop.js"
  ];

  private static readonly string[] UnfingerprintedRoutes =
  [
    "manifest.webmanifest",
    "favicon.ico",
    "cookie-notice.js",
    "register-service-worker.js",
    "_content/Liturg.UI.Razor/marca/icon-192.png",
    "_content/Liturg.UI.Razor/marca/icon-512.png",
    "_content/Liturg.UI.Razor/marca/icon-maskable-512.png",
    "_content/Liturg.UI.Razor/herois/liturgia.avif"
  ];

  /// <summary>
  /// Lê o arquivo <c>Liturg.Web.staticwebassets.endpoints.json</c> publicado ao lado do host.
  /// </summary>
  /// <param name="endpointsFilePath">Caminho absoluto do JSON de endpoints.</param>
  public static ShellPrecacheManifest BuildFromFile(string endpointsFilePath)
  {
    var json = File.ReadAllText(endpointsFilePath);
    return BuildFromEndpointsJson(json);
  }

  /// <summary>
  /// Deriva o pré-cache a partir do conteúdo JSON de endpoints do Blazor.
  /// </summary>
  /// <param name="endpointsJson">JSON com a propriedade <c>Endpoints</c>.</param>
  public static ShellPrecacheManifest BuildFromEndpointsJson(string endpointsJson)
  {
    using var document = JsonDocument.Parse(endpointsJson);
    var endpoints = document.RootElement.GetProperty("Endpoints");

    var urls = new HashSet<string>(StringComparer.Ordinal);
    urls.Add("/");

    foreach (var label in FingerprintedLabels)
    {
      var route = FindFingerprintedRoute(endpoints, label);
      if (route is not null)
      {
        urls.Add(ToAbsoluteUrl(route));
      }
    }

    foreach (var route in UnfingerprintedRoutes)
    {
      if (RouteExists(endpoints, route))
      {
        urls.Add(ToAbsoluteUrl(route));
      }
    }

    var ordered = urls.OrderBy(u => u, StringComparer.Ordinal).ToArray();
    var cacheName = CachePrefix + ComputeStableHash(ordered);
    return new ShellPrecacheManifest(cacheName, ordered);
  }

  private static string? FindFingerprintedRoute(JsonElement endpoints, string label)
  {
    string? best = null;

    foreach (var endpoint in endpoints.EnumerateArray())
    {
      if (!TryGetLabel(endpoint, out var endpointLabel) || endpointLabel != label)
      {
        continue;
      }

      if (!TryGetProperty(endpoint, "fingerprint"))
      {
        continue;
      }

      if (!TryGetRoute(endpoint, out var route) || IsExcludedRoute(route))
      {
        continue;
      }

      if (HasContentEncodingSelector(endpoint))
      {
        continue;
      }

      best = route;
    }

    return best;
  }

  private static bool RouteExists(JsonElement endpoints, string route)
  {
    foreach (var endpoint in endpoints.EnumerateArray())
    {
      if (!TryGetRoute(endpoint, out var candidate))
      {
        continue;
      }

      if (candidate.Equals(route, StringComparison.Ordinal) && !HasContentEncodingSelector(endpoint))
      {
        return true;
      }
    }

    return false;
  }

  private static bool IsExcludedRoute(string route)
  {
    if (route.Contains("service-worker", StringComparison.OrdinalIgnoreCase))
    {
      return true;
    }

    if (route.EndsWith(".gz", StringComparison.OrdinalIgnoreCase)
        || route.EndsWith(".br", StringComparison.OrdinalIgnoreCase)
        || route.EndsWith(".wasm", StringComparison.OrdinalIgnoreCase)
        || route.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
    {
      return true;
    }

    if (route.StartsWith("liturgia", StringComparison.OrdinalIgnoreCase)
        || route.StartsWith("tercos", StringComparison.OrdinalIgnoreCase)
        || route.StartsWith("oracoes", StringComparison.OrdinalIgnoreCase)
        || route.StartsWith("conta", StringComparison.OrdinalIgnoreCase))
    {
      return true;
    }

    return false;
  }

  private static bool HasContentEncodingSelector(JsonElement endpoint)
  {
    if (!endpoint.TryGetProperty("Selectors", out var selectors))
    {
      return false;
    }

    foreach (var selector in selectors.EnumerateArray())
    {
      if (selector.TryGetProperty("Name", out var name)
          && name.GetString() == "Content-Encoding")
      {
        return true;
      }
    }

    return false;
  }

  private static bool TryGetLabel(JsonElement endpoint, out string label)
  {
    label = string.Empty;
    if (!endpoint.TryGetProperty("EndpointProperties", out var properties))
    {
      return false;
    }

    foreach (var property in properties.EnumerateArray())
    {
      if (property.TryGetProperty("Name", out var name)
          && name.GetString() == "label"
          && property.TryGetProperty("Value", out var value))
      {
        var text = value.GetString();
        if (!string.IsNullOrEmpty(text))
        {
          label = text;
          return true;
        }
      }
    }

    return false;
  }

  private static bool TryGetProperty(JsonElement endpoint, string propertyName)
  {
    if (!endpoint.TryGetProperty("EndpointProperties", out var properties))
    {
      return false;
    }

    foreach (var property in properties.EnumerateArray())
    {
      if (property.TryGetProperty("Name", out var name)
          && name.GetString() == propertyName)
      {
        return true;
      }
    }

    return false;
  }

  private static bool TryGetRoute(JsonElement endpoint, out string route)
  {
    route = string.Empty;
    if (!endpoint.TryGetProperty("Route", out var routeElement))
    {
      return false;
    }

    var text = routeElement.GetString();
    if (string.IsNullOrEmpty(text))
    {
      return false;
    }

    route = text;
    return true;
  }

  private static string ToAbsoluteUrl(string route) =>
    route.StartsWith('/') ? route : "/" + route;

  private static string ComputeStableHash(IReadOnlyList<string> urls)
  {
    var payload = string.Join('\n', urls);
    var hash = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
    return Convert.ToHexString(hash)[..12].ToLowerInvariant();
  }
}