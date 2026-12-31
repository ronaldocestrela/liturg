using Liturg.Modules.Prayers.Domain;
using Liturg.Modules.Rosary.Domain;
using Liturg.UI.Razor;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Item de link renderizado no conteúdo SSR semântico inicial do host Web (ADR-0058).
/// </summary>
/// <param name="Title">Título visível do item.</param>
/// <param name="Href">Caminho relativo da rota.</param>
/// <param name="Description">Descrição resumida opcional.</param>
public sealed record SsrContentLink(string Title, string Href, string? Description = null);

/// <summary>
/// Modelo de conteúdo editorial semântico entregue no primeiro HTML do host Web para indexação
/// e conformidade com a Política Google AdSense 10502938, ocultado automaticamente quando o WASM monta.
/// </summary>
/// <param name="HasEditorialContent">Indica se a rota possui conteúdo editorial público para o fallback SSR.</param>
/// <param name="Heading">Título principal (<c>&lt;h1&gt;</c>).</param>
/// <param name="Lead">Parágrafo introdutório.</param>
/// <param name="Paragraphs">Parágrafos editoriais ou texto integral da oração/guia.</param>
/// <param name="Links">Links semânticos de navegação de conteúdo.</param>
public sealed record SsrContentFallbackModel(
  bool HasEditorialContent,
  string Heading,
  string Lead,
  IReadOnlyList<string> Paragraphs,
  IReadOnlyList<SsrContentLink> Links);

/// <summary>
/// Resolve de forma síncrona e determinística o conteúdo editorial inicial de cada rota pública
/// usando exclusivamente os catálogos locais embutidos em <c>Liturg.Client.Shared</c> (ADR-0058).
/// </summary>
public static class SsrContentFallbackResolver
{
  /// <summary>
  /// Resolve o conteúdo semântico inicial para a rota informada.
  /// </summary>
  /// <param name="path">Caminho da requisição HTTP (ex.: <c>/</c>, <c>/oracoes</c>, <c>/oracoes/pai_nosso</c>).</param>
  /// <returns>Modelo de conteúdo SSR semântico.</returns>
  public static SsrContentFallbackModel Resolve(string? path)
  {
    var normalized = AdRoutePolicy.NormalizePath(path) ?? "/";
    var segments = normalized.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

    if (segments.Length == 0 || segments[0] == "liturgia")
    {
      return BuildLiturgyFallback();
    }

    return segments[0] switch
    {
      "oracoes" => segments.Length >= 2
        ? BuildPrayerDetailFallback(segments[1])
        : BuildPrayersListFallback(),
      "tercos" => BuildRosaryFallback(),
      "biblia" => BuildBibleFallback(),
      _ => new SsrContentFallbackModel(
        HasEditorialContent: false,
        Heading: ProductMark.Name,
        Lead: string.Empty,
        Paragraphs: [],
        Links: [])
    };
  }

  private static SsrContentFallbackModel BuildLiturgyFallback()
  {
    var featuredPrayers = PrayerCatalog.AllPrayers
      .Take(6)
      .Select(p => new SsrContentLink(p.Title, $"/oracoes/{p.Id}", p.Subtitle))
      .ToList();

    return new SsrContentFallbackModel(
      HasEditorialContent: true,
      Heading: $"{ProductMark.Name} — Liturgia Diária, Terços e Orações Católicas",
      Lead: "Acompanhe diariamente a Liturgia da Palavra segundo o calendário litúrgico brasileiro (CNBB), reze o Santo Terço conta por conta e consulte orações tradicionais da Igreja Católica.",
      Paragraphs:
      [
        "Na Liturgia Diária você encontra a Primeira Leitura, o Salmo Responsorial, a Segunda Leitura (quando aplicável), o Evangelho do dia e as orações próprias da Missa, com leitura confortável nos modos Pergaminho (claro) e Vigília (escuro).",
        "O LITURG funciona online e offline como aplicativo Web (PWA), preservando suas preferências de leitura e oferecendo acesso gratuito às leituras diárias, aos mistérios do Santo Terço, ao catálogo de orações tradicionais e ao Desafio da Bíblia em 1 Ano."
      ],
      Links:
      [
        new SsrContentLink("Liturgia de Hoje", "/liturgia", "Leituras, Salmo e Evangelho do dia."),
        new SsrContentLink("Santo Terço e Terços Devocionais", "/tercos", "Mistérios Gozosos, Luminosos, Dolorosos, Gloriosos e Terço da Misericórdia."),
        new SsrContentLink("Catálogo de Orações Tradicionais", "/oracoes", "Orações da manhã, da noite, marianas, litúrgicas e em latim."),
        new SsrContentLink("Desafio da Bíblia em 1 Ano", "/biblia", "Plano de leitura integral dos 73 livros da Bíblia Católica em 365 dias."),
        ..featuredPrayers
      ]);
  }

  private static SsrContentFallbackModel BuildPrayersListFallback()
  {
    var links = PrayerCatalog.AllPrayers
      .Select(p => new SsrContentLink(p.Title, $"/oracoes/{p.Id}", p.Subtitle))
      .ToList();

    return new SsrContentFallbackModel(
      HasEditorialContent: true,
      Heading: $"Orações Católicas Tradicionais — {ProductMark.Name}",
      Lead: "Reúne orações tradicionais da Igreja Católica organizadas por categoria, prontas para leitura diária e meditação.",
      Paragraphs:
      [
        $"O catálogo reúne {PrayerCatalog.AllPrayers.Count} orações tradicionais em português e latim, incluindo orações básicas, marianas, da manhã, da noite, ao Espírito Santo e de proteção."
      ],
      Links: links);
  }

  private static SsrContentFallbackModel BuildPrayerDetailFallback(string prayerId)
  {
    var prayer = PrayerCatalog.AllPrayers.FirstOrDefault(
      p => p.Id.Equals(prayerId, StringComparison.OrdinalIgnoreCase));

    if (prayer is null)
    {
      return BuildPrayersListFallback();
    }

    var paragraphs = prayer.Text
      .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
      .ToList();

    return new SsrContentFallbackModel(
      HasEditorialContent: true,
      Heading: prayer.Title,
      Lead: prayer.Subtitle,
      Paragraphs: paragraphs,
      Links:
      [
        new SsrContentLink("Ver todas as orações", "/oracoes"),
        new SsrContentLink("Liturgia Diária", "/liturgia"),
        new SsrContentLink("Santo Terço", "/tercos")
      ]);
  }

  private static SsrContentFallbackModel BuildRosaryFallback()
  {
    var links = RosaryDefinitions.AllRosaries
      .Select(r => new SsrContentLink(r.Title, $"/tercos/{r.PublicId}", r.Subtitle))
      .ToList();

    return new SsrContentFallbackModel(
      HasEditorialContent: true,
      Heading: $"Santo Terço e Terços Devocionais — {ProductMark.Name}",
      Lead: "Reze o Santo Terço conta por conta com os Mistérios Gozosos, Luminosos, Dolorosos e Gloriosos, além de terços devocionais tradicionais.",
      Paragraphs:
      [
        "Cada roteiro apresenta a intenção, o texto completo de cada oração e a meditação dos mistérios correspondentes ao dia da semana, permitindo acompanhar a oração em ritmo sereno."
      ],
      Links: links);
  }

  private static SsrContentFallbackModel BuildBibleFallback() =>
    new(
      HasEditorialContent: true,
      Heading: $"Desafio da Bíblia em 1 Ano — {ProductMark.Name}",
      Lead: "Leia integralmente os 73 livros da Bíblia Católica em 365 dias, em ordem canônica, com distribuição equilibrada por versículos.",
      Paragraphs:
      [
        "O Desafio da Bíblia em 1 Ano organiza a leitura diária do Antigo e do Novo Testamento em metas equilibradas, permitindo acompanhar seu progresso por livro e manter constância na leitura orante das Sagradas Escrituras."
      ],
      Links:
      [
        new SsrContentLink("Liturgia Diária", "/liturgia"),
        new SsrContentLink("Catálogo de Orações", "/oracoes"),
        new SsrContentLink("Santo Terço", "/tercos")
      ]);
}
