namespace Liturg.Tests.Ui.Backoffice;

/// <summary>
/// Garante que a folha de estilos do Backoffice respeita os tokens Pergaminho/Vigília e não usa cores proibidas (<c>agents.md</c> §5).
/// </summary>
public sealed class BackofficeCssForbiddenHexTests
{
  private static readonly string[] Forbidden =
  [
    "#FFFFFF",
    "#000000",
    "#6200EE",
    "#03DAC5"
  ];

  [Fact]
  public void Backoffice_css_nao_contem_hex_proibidos()
  {
    var cssPath = FindBackofficeCss();
    Assert.True(File.Exists(cssPath), $"Arquivo backoffice.css ausente: {cssPath}");

    var content = File.ReadAllText(cssPath);
    foreach (var hex in Forbidden)
    {
      Assert.DoesNotContain(hex, content, StringComparison.OrdinalIgnoreCase);
    }
  }

  private static string FindBackofficeCss()
  {
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null)
    {
      if (File.Exists(Path.Combine(directory.FullName, "Liturg.slnx")))
      {
        return Path.Combine(directory.FullName, "src", "Client", "Liturg.Backoffice", "wwwroot", "backoffice.css");
      }

      directory = directory.Parent;
    }

    throw new InvalidOperationException("Não foi possível localizar Liturg.slnx.");
  }
}
