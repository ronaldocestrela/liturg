namespace Liturg.Tests.Ui;

/// <summary>
/// Contrato de ativos leves da Fase 1 (heróis e ícones PWA).
/// </summary>
public sealed class LiturgPwaHeroAssetTests
{
  private const int MaxHeroWebpBytes = 100 * 1024;
  private const int MaxHeroAvifBytes = 100 * 1024;
  private const int MaxPwaIconPngBytes = 50 * 1024;

  [Fact]
  public void Liturg_css_nao_usa_herois_jpg_como_background()
  {
    var cssPath = FindUiRazorFile("wwwroot", "liturg.css");
    var content = File.ReadAllText(cssPath);
    Assert.DoesNotContain("herois/liturgia.jpg", content, StringComparison.Ordinal);
    Assert.DoesNotContain("herois/tercos.jpg", content, StringComparison.Ordinal);
    Assert.DoesNotContain("herois/oracoes.jpg", content, StringComparison.Ordinal);
  }

  [Theory]
  [InlineData("herois/liturgia.webp")]
  [InlineData("herois/tercos.webp")]
  [InlineData("herois/oracoes.webp")]
  public void Hero_webp_existe_e_fica_abaixo_de_cem_kb(string relativePath)
  {
    var path = Path.Combine(FindUiRazorFile("wwwroot"), relativePath);
    Assert.True(File.Exists(path));
    var length = new FileInfo(path).Length;
    Assert.True(length > 0);
    Assert.True(length < MaxHeroWebpBytes, $"{relativePath}: {length} bytes");
  }

  [Theory]
  [InlineData("herois/liturgia.avif")]
  [InlineData("herois/tercos.avif")]
  [InlineData("herois/oracoes.avif")]
  public void Hero_avif_existe_e_fica_abaixo_de_cem_kb(string relativePath)
  {
    var path = Path.Combine(FindUiRazorFile("wwwroot"), relativePath);
    Assert.True(File.Exists(path));
    var length = new FileInfo(path).Length;
    Assert.True(length > 0);
    Assert.True(length < MaxHeroAvifBytes, $"{relativePath}: {length} bytes");
  }

  [Theory]
  [InlineData("marca/icon-192.png")]
  [InlineData("marca/icon-512.png")]
  [InlineData("marca/icon-maskable-512.png")]
  public void Icones_pwa_png_existem_e_ficam_abaixo_de_cinquenta_kb(string relativePath)
  {
    var path = Path.Combine(FindUiRazorFile("wwwroot"), relativePath);
    Assert.True(File.Exists(path));
    var length = new FileInfo(path).Length;
    Assert.True(length > 0);
    Assert.True(length < MaxPwaIconPngBytes, $"{relativePath}: {length} bytes");
  }

  [Fact]
  public void Wwwroot_nao_mantem_jpg_grandes_de_heroi_ou_logo()
  {
    var wwwroot = FindUiRazorFile("wwwroot");
    Assert.False(File.Exists(Path.Combine(wwwroot, "herois", "liturgia.jpg")));
    Assert.False(File.Exists(Path.Combine(wwwroot, "herois", "tercos.jpg")));
    Assert.False(File.Exists(Path.Combine(wwwroot, "herois", "oracoes.jpg")));
    Assert.False(File.Exists(Path.Combine(wwwroot, "marca", "logo.jpg")));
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