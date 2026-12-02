using Bunit;
using Liturg.UI.Razor.Components;

namespace Liturg.Tests.Ui;

/// <summary>
/// Confirma os três destinos da navegação principal.
/// </summary>
public sealed class LiturgNavigationTests
{
  [Fact]
  public void Navegacao_expoe_liturgia_tercos_e_oracoes()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<LiturgNavigation>();

    var markup = cut.Markup;
    Assert.Contains("Liturgia", markup, StringComparison.Ordinal);
    Assert.Contains("Terços", markup, StringComparison.Ordinal);
    Assert.Contains("Orações", markup, StringComparison.Ordinal);

    Assert.NotNull(cut.Find("[data-destination=\"liturgia\"]"));
    Assert.NotNull(cut.Find("[data-destination=\"tercos\"]"));
    Assert.NotNull(cut.Find("[data-destination=\"oracoes\"]"));
  }
}