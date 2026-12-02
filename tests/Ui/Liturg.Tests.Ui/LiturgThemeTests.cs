using Bunit;
using Liturg.UI.Razor.Theme;

namespace Liturg.Tests.Ui;

/// <summary>
/// Verifica tokens de aparência e escala na raiz do tema.
/// </summary>
public sealed class LiturgThemeTests
{
  [Fact]
  public void Pergaminho_define_tokens_inline_na_raiz()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<LiturgTheme>(parameters => parameters
      .Add(p => p.Appearance, LiturgAppearance.Pergaminho)
      .AddChildContent("<span>conteúdo</span>"));

    var root = cut.Find(".liturg-theme-root");
    Assert.Equal("pergaminho", root.GetAttribute("data-aparencia"));
    var style = root.GetAttribute("style") ?? string.Empty;
    Assert.Contains(ThemeTokens.PergaminhoBackground, style, StringComparison.OrdinalIgnoreCase);
    Assert.Contains(ThemeTokens.PergaminhoText, style, StringComparison.OrdinalIgnoreCase);
    Assert.Contains(ThemeTokens.PergaminhoBorder, style, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public void Vigilia_define_tokens_inline_na_raiz()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<LiturgTheme>(parameters => parameters
      .Add(p => p.Appearance, LiturgAppearance.Vigilia)
      .AddChildContent("<span>conteúdo</span>"));

    var root = cut.Find(".liturg-theme-root");
    Assert.Equal("vigilia", root.GetAttribute("data-aparencia"));
    var style = root.GetAttribute("style") ?? string.Empty;
    Assert.Contains(ThemeTokens.VigiliaBackground, style, StringComparison.OrdinalIgnoreCase);
    Assert.Contains(ThemeTokens.VigiliaText, style, StringComparison.OrdinalIgnoreCase);
    Assert.Contains(ThemeTokens.VigiliaBorder, style, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public void Sistema_nao_forca_paleta_inline()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<LiturgTheme>(parameters => parameters
      .Add(p => p.Appearance, LiturgAppearance.Sistema)
      .AddChildContent("<span>conteúdo</span>"));

    var root = cut.Find(".liturg-theme-root");
    Assert.Equal("sistema", root.GetAttribute("data-aparencia"));
    var style = root.GetAttribute("style") ?? string.Empty;
    Assert.DoesNotContain("--liturg-bg:", style, StringComparison.Ordinal);
    Assert.Contains("--liturg-scale:", style, StringComparison.Ordinal);
  }

  [Theory]
  [InlineData(0.92)]
  [InlineData(1.0)]
  [InlineData(1.15)]
  [InlineData(1.3)]
  public void Cada_escala_aparece_no_atributo_data_escala(decimal factor)
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<LiturgTheme>(parameters => parameters
      .Add(p => p.ReadingScaleFactor, factor)
      .AddChildContent("<span>conteúdo</span>"));

    var root = cut.Find(".liturg-theme-root");
    var expected = factor.ToString(System.Globalization.CultureInfo.InvariantCulture);
    Assert.Equal(expected, root.GetAttribute("data-escala"));
  }
}