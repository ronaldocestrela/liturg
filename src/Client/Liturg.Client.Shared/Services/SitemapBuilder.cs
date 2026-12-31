using System.Text;
using System.Xml.Linq;
using Liturg.Modules.Prayers.Domain;
using Liturg.Modules.Rosary.Domain;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Gera o mapa de URLs (<c>sitemap.xml</c>) com as rotas públicas e os catálogos embutidos do LITURG.
/// </summary>
public static class SitemapBuilder
{
  private static readonly XNamespace SitemapNs = "http://www.sitemaps.org/schemas/sitemap/0.9";

  /// <summary>
  /// Monta o XML do sitemap usando a URL pública configurada ou o origin da requisição.
  /// </summary>
  /// <param name="configuredPublicUrl">URL pública configurada em <c>Site:PublicUrl</c> (opcional).</param>
  /// <param name="requestScheme">Esquema HTTP da requisição atual.</param>
  /// <param name="requestHost">Host da requisição atual.</param>
  /// <returns>Documento XML UTF-8 compatível com o protocolo Sitemaps 0.9.</returns>
  public static string BuildXml(
    string? configuredPublicUrl,
    string? requestScheme,
    string? requestHost)
  {
    var routes = new List<(string Path, string ChangeFreq, string Priority)>
    {
      ("/", "daily", "1.0"),
      ("/liturgia", "daily", "1.0"),
      ("/biblia", "weekly", "0.9"),
      ("/tercos", "weekly", "0.9"),
      ("/oracoes", "weekly", "0.9"),
      ("/termos", "yearly", "0.3"),
      ("/privacidade", "yearly", "0.3"),
      ("/sobre", "monthly", "0.5"),
      ("/contato", "monthly", "0.4")
    };

    foreach (var rosary in RosaryDefinitions.AllRosaries)
    {
      routes.Add(($"/tercos/{rosary.PublicId}", "monthly", "0.8"));
    }

    foreach (var prayer in PrayerCatalog.AllPrayers)
    {
      routes.Add(($"/oracoes/{prayer.Id}", "monthly", "0.7"));
    }

    var urlset = new XElement(
      SitemapNs + "urlset",
      routes.Select(route => new XElement(
        SitemapNs + "url",
        new XElement(
          SitemapNs + "loc",
          PageMetadataResolver.BuildAbsoluteUrl(configuredPublicUrl, requestScheme, requestHost, route.Path)),
        new XElement(SitemapNs + "changefreq", route.ChangeFreq),
        new XElement(SitemapNs + "priority", route.Priority))));

    var document = new XDocument(new XDeclaration("1.0", "utf-8", null), urlset);
    var sb = new StringBuilder();
    sb.Append("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n");
    sb.Append(document.Root);
    return sb.ToString();
  }
}
