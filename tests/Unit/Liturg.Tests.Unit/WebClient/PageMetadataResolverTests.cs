using Liturg.Client.Shared.Services;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Testes de resolução de metadados (SEO, Open Graph e Twitter) por rota.
/// </summary>
public sealed class PageMetadataResolverTests
{
  /// <summary>
  /// Rota raiz retorna título principal, tipo website e indexação habilitada.
  /// </summary>
  [Fact]
  public void Resolve_root_returns_home_metadata()
  {
    var meta = PageMetadataResolver.Resolve("/");

    Assert.Equal("LITURG — Liturgia Diária, Terços e Orações", meta.Title);
    Assert.Contains("liturgia", meta.Description, StringComparison.OrdinalIgnoreCase);
    Assert.Equal("/", meta.CanonicalPath);
    Assert.Equal("website", meta.OgType);
    Assert.Equal("index, follow", meta.Robots);
    Assert.Equal("/og-cover.jpg", meta.ImagePath);
    Assert.Equal("WebApplication", meta.StructuredDataType);
  }

  /// <summary>
  /// Rota da liturgia sem data retorna metadados da liturgia diária.
  /// </summary>
  [Fact]
  public void Resolve_liturgy_returns_daily_liturgy_metadata()
  {
    var meta = PageMetadataResolver.Resolve("/liturgia");

    Assert.Equal("LITURG — Liturgia Diária", meta.Title);
    Assert.Contains("CNBB", meta.Description, StringComparison.Ordinal);
    Assert.Equal("/liturgia", meta.CanonicalPath);
    Assert.Equal("website", meta.OgType);
    Assert.Equal("index, follow", meta.Robots);
  }

  /// <summary>
  /// Rota da liturgia com data ISO válida formata data em português e usa tipo article.
  /// </summary>
  [Fact]
  public void Resolve_liturgy_with_valid_date_formats_date_in_pt_br()
  {
    var meta = PageMetadataResolver.Resolve("/liturgia/2026-12-04");

    Assert.Equal("LITURG — Liturgia de 4 de dezembro de 2026", meta.Title);
    Assert.Contains("4 de dezembro de 2026", meta.Description, StringComparison.Ordinal);
    Assert.Equal("/liturgia/2026-12-04", meta.CanonicalPath);
    Assert.Equal("article", meta.OgType);
    Assert.Equal("index, follow", meta.Robots);
    Assert.Equal("Article", meta.StructuredDataType);
  }

  /// <summary>
  /// Rota da liturgia com data inválida faz fallback seguro para a liturgia diária.
  /// </summary>
  [Fact]
  public void Resolve_liturgy_with_invalid_date_falls_back_to_daily_liturgy()
  {
    var meta = PageMetadataResolver.Resolve("/liturgia/data-invalida");

    Assert.Equal("LITURG — Liturgia Diária", meta.Title);
    Assert.Equal("/liturgia", meta.CanonicalPath);
    Assert.Equal("website", meta.OgType);
  }

  /// <summary>
  /// Hub de terços retorna metadados específicos.
  /// </summary>
  [Fact]
  public void Resolve_rosary_hub_returns_rosary_metadata()
  {
    var meta = PageMetadataResolver.Resolve("/tercos");

    Assert.Equal("LITURG — Terços Guiados", meta.Title);
    Assert.Equal("/tercos", meta.CanonicalPath);
    Assert.Equal("website", meta.OgType);
    Assert.Equal("index, follow", meta.Robots);
  }

  /// <summary>
  /// Terço específico com conjunto de mistérios inclui nome do terço e do conjunto.
  /// </summary>
  [Fact]
  public void Resolve_rosary_player_with_mystery_set_includes_both_titles()
  {
    var meta = PageMetadataResolver.Resolve("/tercos/SANTO_TERCO", "GOZOSOS");

    Assert.Equal("LITURG — Santo Terço · Mistérios Gozosos", meta.Title);
    Assert.Contains("Mistérios Gozosos", meta.Description, StringComparison.Ordinal);
    Assert.Equal("/tercos/SANTO_TERCO", meta.CanonicalPath);
    Assert.Equal("article", meta.OgType);
    Assert.Equal("index, follow", meta.Robots);
  }

  /// <summary>
  /// Terço da Misericórdia resolve título e subtítulo do domínio.
  /// </summary>
  [Fact]
  public void Resolve_mercy_chaplet_uses_domain_definition()
  {
    var meta = PageMetadataResolver.Resolve("/tercos/DIVINA_MISERICORDIA");

    Assert.Equal("LITURG — Terço da Misericórdia", meta.Title);
    Assert.Contains("Santa Faustina", meta.Description, StringComparison.Ordinal);
    Assert.Equal("/tercos/DIVINA_MISERICORDIA", meta.CanonicalPath);
    Assert.Equal("article", meta.OgType);
  }

  /// <summary>
  /// Lista de orações retorna metadados do devocionário.
  /// </summary>
  [Fact]
  public void Resolve_prayers_list_returns_devotional_metadata()
  {
    var meta = PageMetadataResolver.Resolve("/oracoes");

    Assert.Equal("LITURG — Orações Tradicionais", meta.Title);
    Assert.Equal("/oracoes", meta.CanonicalPath);
    Assert.Equal("website", meta.OgType);
    Assert.Equal("index, follow", meta.Robots);
  }

  /// <summary>
  /// Oração específica resolve título e subtítulo a partir do catálogo embutido.
  /// </summary>
  [Fact]
  public void Resolve_prayer_detail_uses_prayer_catalog()
  {
    var meta = PageMetadataResolver.Resolve("/oracoes/pai_nosso");

    Assert.Equal("LITURG — Pai-Nosso", meta.Title);
    Assert.Equal("/oracoes/pai_nosso", meta.CanonicalPath);
    Assert.Equal("article", meta.OgType);
    Assert.Equal("index, follow", meta.Robots);
    Assert.Equal("Article", meta.StructuredDataType);
  }

  /// <summary>
  /// Oração inexistente retorna noindex e página não encontrada.
  /// </summary>
  [Fact]
  public void Resolve_unknown_prayer_returns_noindex()
  {
    var meta = PageMetadataResolver.Resolve("/oracoes/nao_existe");

    Assert.Equal("LITURG — Página não encontrada", meta.Title);
    Assert.Equal("noindex, nofollow", meta.Robots);
  }

  /// <summary>
  /// Rota de conta retorna título específico e bloqueia indexação.
  /// </summary>
  [Fact]
  public void Resolve_account_route_returns_account_metadata_with_noindex()
  {
    var meta = PageMetadataResolver.Resolve("/conta");

    Assert.Equal("LITURG — Conta", meta.Title);
    Assert.Equal("/conta", meta.CanonicalPath);
    Assert.Equal("website", meta.OgType);
    Assert.Equal("noindex, nofollow", meta.Robots);
  }

  /// <summary>
  /// Rota /biblia retorna metadados indexáveis do Desafio da Bíblia em 1 Ano.
  /// </summary>
  [Fact]
  public void Resolve_bible_route_returns_indexable_metadata()
  {
    var meta = PageMetadataResolver.Resolve("/biblia");

    Assert.Equal("LITURG — Desafio da Bíblia em 1 Ano", meta.Title);
    Assert.Equal("/biblia", meta.CanonicalPath);
    Assert.Equal("website", meta.OgType);
    Assert.Equal("index, follow", meta.Robots);
    Assert.Contains("/biblia", SitemapBuilder.BuildXml("https://liturg.app", "https", "liturg.app"), StringComparison.Ordinal);
  }

  /// <summary>
  /// Rotas legais (/termos e /privacidade) retornam metadados indexáveis e canônicos.
  /// </summary>
  [Theory]
  [InlineData("/termos", "LITURG — Termos de Serviço", "/termos")]
  [InlineData("/privacidade", "LITURG — Política de Privacidade", "/privacidade")]
  public void Resolve_legal_routes_returns_indexable_metadata(string path, string expectedTitle, string expectedCanonical)
  {
    var meta = PageMetadataResolver.Resolve(path);

    Assert.Equal(expectedTitle, meta.Title);
    Assert.Equal(expectedCanonical, meta.CanonicalPath);
    Assert.Equal("website", meta.OgType);
    Assert.Equal("index, follow", meta.Robots);
  }

  /// <summary>
  /// Rotas internas ou de erro bloqueiam indexação.
  /// </summary>
  [Theory]
  [InlineData("/preview")]
  [InlineData("/not-found")]
  [InlineData("/Error")]
  [InlineData("/rota-que-nao-existe")]
  public void Resolve_internal_and_error_routes_return_noindex(string path)
  {
    var meta = PageMetadataResolver.Resolve(path);

    Assert.Equal("noindex, nofollow", meta.Robots);
  }

  /// <summary>
  /// Construção de URL absoluta prioriza URL pública configurada e evita barras duplicadas.
  /// </summary>
  [Fact]
  public void BuildAbsoluteUrl_prefers_configured_public_url()
  {
    var url = PageMetadataResolver.BuildAbsoluteUrl(
      "https://liturg.app/",
      "http",
      "localhost:8080",
      "/oracoes/pai_nosso");

    Assert.Equal("https://liturg.app/oracoes/pai_nosso", url);
  }

  /// <summary>
  /// Quando URL pública não está configurada, usa esquema e host da requisição.
  /// </summary>
  [Fact]
  public void BuildAbsoluteUrl_falls_back_to_request_origin()
  {
    var url = PageMetadataResolver.BuildAbsoluteUrl(
      null,
      "https",
      "dev.liturg.local",
      "/og-cover.jpg");

    Assert.Equal("https://dev.liturg.local/og-cover.jpg", url);
  }

  /// <summary>
  /// Rota do Assistente retorna metadados internos (noindex, nofollow).
  /// </summary>
  [Fact]
  public void Resolve_assistant_returns_internal_metadata()
  {
    var meta = PageMetadataResolver.Resolve("/assistente");

    Assert.Equal("LITURG — Assistente Bíblico e Catequético", meta.Title);
    Assert.Equal("/assistente", meta.CanonicalPath);
    Assert.Equal("noindex, nofollow", meta.Robots);
  }
}
