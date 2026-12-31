using Liturg.Client.Shared.Services;

namespace Liturg.Tests.Unit.Client;

/// <summary>
/// Testes unitários do conteúdo SSR semântico entregue no primeiro HTML do host Web (ADR-0058).
/// </summary>
public sealed class SsrContentFallbackResolverTests
{
  [Theory]
  [InlineData("/")]
  [InlineData("/liturgia")]
  [InlineData("/liturgia/2026-12-31")]
  [InlineData("/oracoes")]
  [InlineData("/oracoes/pai_nosso")]
  [InlineData("/tercos")]
  [InlineData("/biblia")]
  public void Public_editorial_routes_return_rich_ssr_content(string route)
  {
    var model = SsrContentFallbackResolver.Resolve(route);

    Assert.True(model.HasEditorialContent);
    Assert.False(string.IsNullOrWhiteSpace(model.Heading));
    Assert.False(string.IsNullOrWhiteSpace(model.Lead));
    Assert.NotEmpty(model.Paragraphs);
    Assert.NotEmpty(model.Links);
  }

  [Theory]
  [InlineData("/conta")]
  [InlineData("/assistente")]
  [InlineData("/Error")]
  [InlineData("/not-found")]
  [InlineData("/preview")]
  [InlineData("/privacidade")]
  [InlineData("/termos")]
  [InlineData("/sobre")]
  [InlineData("/contato")]
  public void Non_editorial_or_dedicated_ssr_routes_do_not_emit_fallback_shell(string route)
  {
    var model = SsrContentFallbackResolver.Resolve(route);

    Assert.False(model.HasEditorialContent);
  }
}
