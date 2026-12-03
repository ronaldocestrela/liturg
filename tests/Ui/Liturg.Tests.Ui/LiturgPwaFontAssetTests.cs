namespace Liturg.Tests.Ui;

/// <summary>
/// Contrato de fontes WOFF2 da Fase 7 (identidade visual, peso menor que TTF legado).
/// </summary>
public sealed class LiturgPwaFontAssetTests
{
  private const int LegacyTtfTotalBytes = 106_116;

  [Theory]
  [InlineData("fonts/plus_jakarta_sans.woff2")]
  [InlineData("fonts/cormorant_garamond.woff2")]
  public void Fonte_woff2_existe(string relativePath)
  {
    var path = Path.Combine(FindUiRazorFile("wwwroot"), relativePath);
    Assert.True(File.Exists(path));
    Assert.True(new FileInfo(path).Length > 0);
  }

  [Fact]
  public void Soma_woff2_fica_abaixo_dos_ttf_legados()
  {
    var wwwroot = FindUiRazorFile("wwwroot");
    var jakarta = new FileInfo(Path.Combine(wwwroot, "fonts", "plus_jakarta_sans.woff2")).Length;
    var cormorant = new FileInfo(Path.Combine(wwwroot, "fonts", "cormorant_garamond.woff2")).Length;
    Assert.True(jakarta + cormorant < LegacyTtfTotalBytes, $"{jakarta + cormorant} >= {LegacyTtfTotalBytes}");
  }

  [Fact]
  public void Liturg_css_declara_fontes_woff2_com_swap()
  {
    var cssPath = FindUiRazorFile("wwwroot", "liturg.css");
    var content = File.ReadAllText(cssPath);
    Assert.Contains("fonts/plus_jakarta_sans.woff2", content, StringComparison.Ordinal);
    Assert.Contains("fonts/cormorant_garamond.woff2", content, StringComparison.Ordinal);
    Assert.Contains("format(\"woff2\")", content, StringComparison.Ordinal);
    Assert.Contains("font-display: swap", content, StringComparison.Ordinal);
    Assert.DoesNotContain(".ttf", content, StringComparison.Ordinal);
  }

  [Fact]
  public void Wwwroot_fonts_nao_mantem_ttf()
  {
    var fontsDir = Path.Combine(FindUiRazorFile("wwwroot"), "fonts");
    Assert.False(File.Exists(Path.Combine(fontsDir, "plus_jakarta_sans.ttf")));
    Assert.False(File.Exists(Path.Combine(fontsDir, "cormorant_garamond.ttf")));
  }

  private static string FindUiRazorFile(params string[] parts)
  {
    var directory = new DirectoryInfo(AppContext.BaseDirectory);

    while (directory is not null)
    {
      var root = directory.FullName;
      if (File.Exists(Path.Combine(root, "Liturg.slnx")))
      {
        return Path.Combine(new[] { root, "src", "Client", "Liturg.UI.Razor" }.Concat(parts).ToArray());
      }

      var candidate = Path.Combine(
        new[] { directory.FullName, "src", "Client", "Liturg.UI.Razor" }.Concat(parts).ToArray());
      if (File.Exists(candidate) || Directory.Exists(candidate))
      {
        return candidate;
      }

      directory = directory.Parent;
    }

    throw new InvalidOperationException("Não foi possível localizar Liturg.UI.Razor.");
  }
}