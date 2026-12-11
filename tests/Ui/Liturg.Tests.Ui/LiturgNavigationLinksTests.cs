using AngleSharp.Dom;
using Bunit;
using Liturg.UI.Razor.Components;
using Liturg.UI.Razor.Models;

namespace Liturg.Tests.Ui;

/// <summary>
/// Navegação principal aponta para rotas reais (Fase 7).
/// </summary>
public sealed class LiturgNavigationLinksTests
{
  /// <summary>
  /// Destinos apontam para /liturgia, /tercos, /oracoes, /assistente e /conta.
  /// </summary>
  [Fact]
  public void Navigation_uses_real_hrefs()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<LiturgNavigation>(parameters =>
      parameters.Add(p => p.Selected, NavigationDestination.Liturgia));

    var links = cut.FindAll("a.liturg-nav-item");
    Assert.Equal(5, links.Count);
    Assert.Equal("/liturgia", links[0].GetAttribute("href"));
    Assert.Equal("/tercos", links[1].GetAttribute("href"));
    Assert.Equal("/oracoes", links[2].GetAttribute("href"));
    Assert.Equal("/assistente", links[3].GetAttribute("href"));
    Assert.Equal("/conta", links[4].GetAttribute("href"));
  }
}