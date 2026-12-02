using Bunit;
using Liturg.UI.Razor.Components;
using Liturg.UI.Razor.Models;

namespace Liturg.Tests.Ui;

/// <summary>
/// Garante exclusividade mútua dos selos de origem.
/// </summary>
public sealed class OriginBadgeTests
{
  [Fact]
  public void Ao_vivo_exibe_apenas_selo_cnbb()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<OriginBadge>(parameters => parameters
      .Add(p => p.Origin, ContentOriginKind.AoVivo));

    var markup = cut.Markup;
    Assert.Contains("CNBB • Atualizado", markup, StringComparison.Ordinal);
    Assert.DoesNotContain("Modo offline", markup, StringComparison.Ordinal);
  }

  [Fact]
  public void Catalogo_offline_exibe_apenas_modo_offline()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<OriginBadge>(parameters => parameters
      .Add(p => p.Origin, ContentOriginKind.CatalogoOffline));

    var markup = cut.Markup;
    Assert.Contains("Modo offline", markup, StringComparison.Ordinal);
    Assert.DoesNotContain("CNBB • Atualizado", markup, StringComparison.Ordinal);
  }
}