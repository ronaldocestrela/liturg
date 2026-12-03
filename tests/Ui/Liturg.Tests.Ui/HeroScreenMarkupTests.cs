using Bunit;
using Liturg.UI.Razor.Samples;
using Liturg.UI.Razor.Screens;

namespace Liturg.Tests.Ui;

/// <summary>
/// Cada tela carrega apenas o herói da própria variante (Fase 1).
/// </summary>
public sealed class HeroScreenMarkupTests
{
  [Fact]
  public void Liturgia_referencia_somente_heroi_liturgia()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<LiturgyScreen>(parameters => parameters
      .Add(p => p.Model, UiSampleData.LiturgyAoVivo));

    Assert.Contains("herois/liturgia.webp", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("herois/liturgia.avif", cut.Markup, StringComparison.Ordinal);
    Assert.DoesNotContain("herois/tercos", cut.Markup, StringComparison.Ordinal);
    Assert.DoesNotContain("herois/oracoes", cut.Markup, StringComparison.Ordinal);
  }

  [Fact]
  public void Rosary_hub_referencia_somente_heroi_tercos()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<RosaryHubScreen>(parameters => parameters
      .Add(p => p.Model, UiSampleData.RosaryHub));

    Assert.Contains("herois/tercos.webp", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("herois/tercos.avif", cut.Markup, StringComparison.Ordinal);
    Assert.DoesNotContain("herois/liturgia", cut.Markup, StringComparison.Ordinal);
    Assert.DoesNotContain("herois/oracoes", cut.Markup, StringComparison.Ordinal);
  }

  [Fact]
  public void Prayers_list_referencia_somente_heroi_oracoes()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<PrayersListScreen>(parameters => parameters
      .Add(p => p.Model, UiSampleData.PrayersWithItems));

    Assert.Contains("herois/oracoes.webp", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("herois/oracoes.avif", cut.Markup, StringComparison.Ordinal);
    Assert.DoesNotContain("herois/liturgia", cut.Markup, StringComparison.Ordinal);
    Assert.DoesNotContain("herois/tercos", cut.Markup, StringComparison.Ordinal);
  }
}