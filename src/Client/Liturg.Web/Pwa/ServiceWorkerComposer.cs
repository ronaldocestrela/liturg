using System.Text.Json;

namespace Liturg.Web.Pwa;

/// <summary>
/// Injeta nome de cache e URLs da casca no template do service worker.
/// </summary>
public static class ServiceWorkerComposer
{
  private const string CachePlaceholder = "__LITURG_SHELL_CACHE__";
  private const string UrlsPlaceholder = "__LITURG_SHELL_URLS__";

  /// <summary>
  /// Substitui os marcadores do template pelos valores do pré-cache.
  /// </summary>
  /// <param name="template">Conteúdo de <c>wwwroot/service-worker.js</c>.</param>
  /// <param name="manifest">URLs e nome do cache da casca.</param>
  public static string Compose(string template, ShellPrecacheManifest manifest)
  {
    var urlsJson = JsonSerializer.Serialize(manifest.Urls);
    return template
      .Replace(CachePlaceholder, manifest.CacheName, StringComparison.Ordinal)
      .Replace(UrlsPlaceholder, urlsJson, StringComparison.Ordinal);
  }

  /// <summary>
  /// Carrega o template do wwwroot e compõe o worker com o manifesto publicado.
  /// </summary>
  /// <param name="webRootPath">Pasta <c>wwwroot</c> do host.</param>
  /// <param name="endpointsFilePath">Caminho do JSON de endpoints estáticos.</param>
  public static string ComposeFromPublishedAssets(string webRootPath, string endpointsFilePath)
  {
    var templatePath = Path.Combine(webRootPath, "service-worker.js");
    var template = File.ReadAllText(templatePath);
    var manifest = ShellPrecache.BuildFromFile(endpointsFilePath);
    return Compose(template, manifest);
  }
}