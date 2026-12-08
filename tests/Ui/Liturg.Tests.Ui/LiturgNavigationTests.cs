using Bunit;
using Liturg.UI.Razor.Components;

namespace Liturg.Tests.Ui;

/// <summary>
/// Confirma os cinco destinos da navegação principal.
/// </summary>
public sealed class LiturgNavigationTests
{
  [Fact]
  public void Navegacao_expoe_liturgia_tercos_oracoes_assistente_e_conta()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<LiturgNavigation>();

    var markup = cut.Markup;
    Assert.Contains("Liturgia", markup, StringComparison.Ordinal);
    Assert.Contains("Terços", markup, StringComparison.Ordinal);
    Assert.Contains("Orações", markup, StringComparison.Ordinal);
    Assert.Contains("Assistente", markup, StringComparison.Ordinal);
    Assert.Contains("Conta", markup, StringComparison.Ordinal);

    Assert.NotNull(cut.Find("[data-destination=\"liturgia\"]"));
    Assert.NotNull(cut.Find("[data-destination=\"tercos\"]"));
    Assert.NotNull(cut.Find("[data-destination=\"oracoes\"]"));
    Assert.NotNull(cut.Find("[data-destination=\"assistente\"]"));
    Assert.NotNull(cut.Find("[data-destination=\"conta\"]"));
  }
}