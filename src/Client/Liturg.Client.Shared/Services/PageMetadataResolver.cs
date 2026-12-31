using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using Liturg.Modules.Prayers.Domain;
using Liturg.Modules.Rosary.Domain;
using Liturg.SharedKernel;
using Liturg.UI.Razor;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Resolve metadados de SEO e compartilhamento social por rota usando os catálogos locais embutidos.
/// </summary>
public static class PageMetadataResolver
{
  private const string DefaultImagePath = "/og-cover.jpg";
  private const string DefaultImageAlt = "LITURG — Liturgia Diária, Terços Guiados e Orações Tradicionais";
  private const string IndexFollow = "index, follow";
  private const string NoIndexNoFollow = "noindex, nofollow";

  private static readonly JsonSerializerOptions JsonLdOptions = new()
  {
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    WriteIndented = false
  };

  /// <summary>
  /// Resolve os metadados correspondentes ao caminho da URL e ao conjunto de mistérios opcional.
  /// </summary>
  /// <param name="path">Caminho da rota (ex.: <c>/</c>, <c>/liturgia/2026-12-04</c>, <c>/oracoes/pai_nosso</c>).</param>
  /// <param name="mysterySetQuery">Valor opcional da query string <c>conjunto</c> nas rotas de terço.</param>
  /// <returns>Os metadados completos para renderização no <c>&lt;head&gt;</c> e na navegação SPA.</returns>
  public static PageMetadata Resolve(string? path, string? mysterySetQuery = null)
  {
    var normalized = NormalizePath(path);

    if (normalized == "/")
    {
      return new PageMetadata(
        $"{ProductMark.Name} — Liturgia Diária, Terços e Orações",
        "Aplicativo católico para acompanhar a liturgia diária (CNBB), rezar o Santo Terço conta por conta e consultar orações tradicionais, inclusive sem internet.",
        "/",
        "website",
        IndexFollow,
        DefaultImagePath,
        DefaultImageAlt,
        "WebApplication");
    }

    var segments = normalized.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
    if (segments.Length == 0)
    {
      return Resolve("/");
    }

    var root = segments[0].ToLowerInvariant();
    return root switch
    {
      "liturgia" => ResolveLiturgy(segments),
      "biblia" => new PageMetadata(
        $"{ProductMark.Name} — Desafio da Bíblia em 1 Ano",
        "Leia integralmente os 73 livros da Bíblia Católica em 365 dias, em ordem canônica, com ritmo equilibrado por versículos, acompanhamento por livro e integração ao Calendário Devocional.",
        "/biblia",
        "website",
        IndexFollow,
        DefaultImagePath,
        DefaultImageAlt,
        "WebApplication"),
      "tercos" => ResolveRosary(segments, mysterySetQuery),
      "oracoes" => ResolvePrayers(segments),
      "assistente" => CreateInternalMetadata(
        $"{ProductMark.Name} — Assistente Bíblico e Catequético",
        "Converse com o Assistente Bíblico e Catequético do LITURG fundamentado na Bíblia Católica e no Catecismo da Igreja Católica.",
        "/assistente"),
      "conta" => CreateInternalMetadata(
        $"{ProductMark.Name} — Conta",
        "Acesse sua conta LITURG ou consulte seus dados para sincronizar orações favoritas, progresso dos terços e preferências de leitura.",
        "/conta"),
      "termos" => new PageMetadata(
        $"{ProductMark.Name} — Termos de Serviço",
        "Termos de Serviço do aplicativo católico LITURG (Web/PWA, Android e iOS): condições de uso, conta opcional, conteúdo litúrgico e modo offline.",
        "/termos",
        "website",
        IndexFollow,
        DefaultImagePath,
        DefaultImageAlt,
        "WebApplication"),
      "privacidade" => new PageMetadata(
        $"{ProductMark.Name} — Política de Privacidade",
        "Política de Privacidade do aplicativo LITURG em conformidade com a LGPD: dados coletados, uso offline, login social e escolha de cookies.",
        "/privacidade",
        "website",
        IndexFollow,
        DefaultImagePath,
        DefaultImageAlt,
        "WebApplication"),
      "sobre" => new PageMetadata(
        $"{ProductMark.Name} — Sobre o Projeto",
        "Conheça o propósito do LITURG, as fontes da Liturgia Diária, dos Terços e das Orações tradicionais, e nosso compromisso com a leitura orante sem distrações.",
        "/sobre",
        "website",
        IndexFollow,
        DefaultImagePath,
        DefaultImageAlt,
        "WebApplication"),
      "contato" => new PageMetadata(
        $"{ProductMark.Name} — Contato",
        "Canais oficiais de contato da equipe LITURG para suporte, sugestões, correções de texto e solicitações de privacidade (LGPD).",
        "/contato",
        "website",
        IndexFollow,
        DefaultImagePath,
        DefaultImageAlt,
        "WebApplication"),
      "preview" => CreateInternalMetadata(
        $"{ProductMark.Name} — Pré-visualização",
        "Amostra interna da biblioteca visual do LITURG.",
        "/preview"),
      "error" => CreateInternalMetadata(
        $"{ProductMark.Name} — Erro",
        "Ocorreu um erro ao processar a solicitação no LITURG.",
        "/Error"),
      "not-found" => CreateNotFoundMetadata("/not-found"),
      _ => CreateNotFoundMetadata(normalized)
    };
  }

  /// <summary>
  /// Constrói uma URL absoluta válida priorizando a URL pública configurada.
  /// </summary>
  /// <param name="configuredPublicUrl">URL pública configurada em <c>Site:PublicUrl</c> (opcional).</param>
  /// <param name="requestScheme">Esquema HTTP da requisição atual (fallback).</param>
  /// <param name="requestHost">Host da requisição atual (fallback).</param>
  /// <param name="relativePath">Caminho relativo iniciado por <c>/</c>.</param>
  /// <returns>URL absoluta normalizada.</returns>
  public static string BuildAbsoluteUrl(
    string? configuredPublicUrl,
    string? requestScheme,
    string? requestHost,
    string relativePath)
  {
    var cleanRelative = string.IsNullOrWhiteSpace(relativePath)
      ? "/"
      : (relativePath.StartsWith('/') ? relativePath : "/" + relativePath);

    if (!string.IsNullOrWhiteSpace(configuredPublicUrl))
    {
      return configuredPublicUrl.Trim().TrimEnd('/') + cleanRelative;
    }

    if (!string.IsNullOrWhiteSpace(requestHost))
    {
      var scheme = string.IsNullOrWhiteSpace(requestScheme) ? "https" : requestScheme.Trim();
      return $"{scheme}://{requestHost.Trim().TrimEnd('/')}{cleanRelative}";
    }

    return cleanRelative;
  }

  /// <summary>
  /// Serializa dados estruturados Schema.org em formato JSON-LD para a rota informada.
  /// </summary>
  /// <param name="metadata">Metadados resolvidos da rota.</param>
  /// <param name="canonicalUrl">URL absoluta canônica da página.</param>
  /// <param name="imageUrl">URL absoluta da imagem social.</param>
  /// <returns>String JSON-LD pronta para inserção em <c>&lt;script type="application/ld+json"&gt;</c>.</returns>
  public static string BuildJsonLd(PageMetadata metadata, string canonicalUrl, string imageUrl)
  {
    if (metadata.StructuredDataType == "Article")
    {
      var article = new Dictionary<string, object?>
      {
        ["@context"] = "https://schema.org",
        ["@type"] = "Article",
        ["headline"] = metadata.Title,
        ["description"] = metadata.Description,
        ["inLanguage"] = "pt-BR",
        ["mainEntityOfPage"] = canonicalUrl,
        ["image"] = imageUrl,
        ["publisher"] = new Dictionary<string, object?>
        {
          ["@type"] = "Organization",
          ["name"] = ProductMark.Name
        }
      };

      return JsonSerializer.Serialize(article, JsonLdOptions).Replace("</", "<\\/", StringComparison.Ordinal);
    }

    var webApp = new Dictionary<string, object?>
    {
      ["@context"] = "https://schema.org",
      ["@type"] = "WebApplication",
      ["name"] = ProductMark.Name,
      ["alternateName"] = metadata.Title,
      ["description"] = metadata.Description,
      ["url"] = canonicalUrl,
      ["image"] = imageUrl,
      ["inLanguage"] = "pt-BR",
      ["applicationCategory"] = "LifestyleApplication",
      ["operatingSystem"] = "Web, Android, iOS"
    };

    return JsonSerializer.Serialize(webApp, JsonLdOptions).Replace("</", "<\\/", StringComparison.Ordinal);
  }

  private static PageMetadata ResolveLiturgy(string[] segments)
  {
    if (segments.Length >= 2
        && DateOnly.TryParseExact(
          segments[1],
          "yyyy-MM-dd",
          CultureInfo.InvariantCulture,
          DateTimeStyles.None,
          out var date))
    {
      var formattedDate = LiturgicalDateText.Format(date);
      return new PageMetadata(
        $"{ProductMark.Name} — Liturgia de {formattedDate}",
        $"Leituras, salmo responsorial, Evangelho e orações da Missa para {formattedDate} no LITURG, com base no lecionário da CNBB.",
        $"/liturgia/{date:yyyy-MM-dd}",
        "article",
        IndexFollow,
        DefaultImagePath,
        DefaultImageAlt,
        "Article");
    }

    return new PageMetadata(
      $"{ProductMark.Name} — Liturgia Diária",
      "Acompanhe as leituras, o salmo responsorial, o Evangelho e as orações da Missa de hoje com base no lecionário da CNBB, mesmo sem conexão.",
      "/liturgia",
      "website",
      IndexFollow,
      DefaultImagePath,
      DefaultImageAlt,
      "WebApplication");
  }

  private static PageMetadata ResolveRosary(string[] segments, string? mysterySetQuery)
  {
    if (segments.Length == 1)
    {
      return new PageMetadata(
        $"{ProductMark.Name} — Terços Guiados",
        "Reze o Santo Terço pelos mistérios do dia, o Terço da Misericórdia e o Terço de São José conta por conta, com progresso salvo no dispositivo.",
        "/tercos",
        "website",
        IndexFollow,
        DefaultImagePath,
        DefaultImageAlt,
        "WebApplication");
    }

    var tipo = Uri.UnescapeDataString(segments[1]);
    var rosary = RosaryDefinitions.FindRosaryByPublicId(tipo);
    if (rosary is null)
    {
      return CreateNotFoundMetadata($"/tercos/{tipo}");
    }

    var mysterySet = !string.IsNullOrWhiteSpace(mysterySetQuery)
      ? RosaryDefinitions.FindMysterySetByPublicId(mysterySetQuery.Trim())
      : null;

    if (mysterySet is not null)
    {
      return new PageMetadata(
        $"{ProductMark.Name} — {rosary.Title} · {mysterySet.Title}",
        $"Reze o {rosary.Title} ({mysterySet.Title}) conta por conta no {ProductMark.Name}. {mysterySet.Description}",
        $"/tercos/{rosary.PublicId}",
        "article",
        IndexFollow,
        DefaultImagePath,
        DefaultImageAlt,
        "Article");
    }

    return new PageMetadata(
      $"{ProductMark.Name} — {rosary.Title}",
      $"Reze o {rosary.Title} conta por conta no {ProductMark.Name}. {rosary.Subtitle}.",
      $"/tercos/{rosary.PublicId}",
      "article",
      IndexFollow,
      DefaultImagePath,
      DefaultImageAlt,
      "Article");
  }

  private static PageMetadata ResolvePrayers(string[] segments)
  {
    if (segments.Length == 1)
    {
      return new PageMetadata(
        $"{ProductMark.Name} — Orações Tradicionais",
        "Devocionário católico com o Pai-Nosso, Ave-Maria, Angelus, Salve Rainha e outras orações essenciais, marianas e eucarísticas disponíveis offline.",
        "/oracoes",
        "website",
        IndexFollow,
        DefaultImagePath,
        DefaultImageAlt,
        "WebApplication");
    }

    var id = Uri.UnescapeDataString(segments[1]);
    var result = PrayerCatalog.GetById(id);
    if (result.IsFailure)
    {
      return CreateNotFoundMetadata($"/oracoes/{id}");
    }

    var prayer = result.Value;
    return new PageMetadata(
      $"{ProductMark.Name} — {prayer.Title}",
      $"{prayer.Title}: {prayer.Subtitle}. Leia e reze no devocionário católico {ProductMark.Name}, disponível também offline.",
      $"/oracoes/{prayer.Id}",
      "article",
      IndexFollow,
      DefaultImagePath,
      DefaultImageAlt,
      "Article");
  }

  private static PageMetadata CreateInternalMetadata(string title, string description, string canonicalPath) =>
    new(
      title,
      description,
      canonicalPath,
      "website",
      NoIndexNoFollow,
      DefaultImagePath,
      DefaultImageAlt,
      "WebApplication");

  private static PageMetadata CreateNotFoundMetadata(string canonicalPath) =>
    CreateInternalMetadata(
      $"{ProductMark.Name} — Página não encontrada",
      "O conteúdo solicitado não foi encontrado no LITURG.",
      canonicalPath);

  private static string NormalizePath(string? path)
  {
    if (string.IsNullOrWhiteSpace(path))
    {
      return "/";
    }

    var trimmed = path.Trim();
    var queryIndex = trimmed.IndexOf('?');
    if (queryIndex >= 0)
    {
      trimmed = trimmed[..queryIndex];
    }

    var hashIndex = trimmed.IndexOf('#');
    if (hashIndex >= 0)
    {
      trimmed = trimmed[..hashIndex];
    }

    if (!trimmed.StartsWith('/'))
    {
      trimmed = "/" + trimmed;
    }

    return trimmed.Length > 1 ? trimmed.TrimEnd('/') : "/";
  }
}
