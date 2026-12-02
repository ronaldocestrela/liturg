namespace Liturg.Tests.Ui;

/// <summary>
/// A folha de tokens não usa cores proibidas pelo guia.
/// </summary>
public sealed class LiturgCssForbiddenHexTests
{
  private static readonly string[] Forbidden =
  [
    "#FFFFFF",
    "#000000",
    "#6200EE",
    "#03DAC5"
  ];

  [Fact]
  public void Liturg_css_nao_contem_hex_proibidos()
  {
    var cssPath = FindCssFile();
    var content = File.ReadAllText(cssPath);

    foreach (var hex in Forbidden)
    {
      Assert.DoesNotContain(hex, content, StringComparison.OrdinalIgnoreCase);
    }
  }

  private static string FindCssFile()
  {
    var directory = new DirectoryInfo(AppContext.BaseDirectory);

    while (directory is not null)
    {
      var candidate = Path.Combine(directory.FullName, "src", "Client", "Liturg.UI.Razor", "wwwroot", "liturg.css");
      if (File.Exists(candidate))
      {
        return candidate;
      }

      if (File.Exists(Path.Combine(directory.FullName, "Liturg.slnx")))
      {
        return Path.Combine(directory.FullName, "src", "Client", "Liturg.UI.Razor", "wwwroot", "liturg.css");
      }

      directory = directory.Parent;
    }

    throw new InvalidOperationException("Não foi possível localizar liturg.css.");
  }
}