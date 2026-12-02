using Bunit;
using Liturg.UI.Razor.Components;

namespace Liturg.Tests.Ui;

/// <summary>
/// Verifica marcação da conta e dezena atuais no arco.
/// </summary>
public sealed class RosaryBeadArcTests
{
  [Fact]
  public void Arco_marca_conta_atual_e_dezena_recebidas()
  {
    const int currentBead = 2;
    const int currentDecade = 2;

    using var ctx = new BunitContext();
    var cut = ctx.Render<RosaryBeadArc>(parameters => parameters
      .Add(p => p.CurrentBeadIndex, currentBead)
      .Add(p => p.CurrentDecade, currentDecade));

    var arc = cut.Find(".rosary-arc");
    Assert.Equal(currentBead.ToString(), arc.GetAttribute("data-current-bead"));
    Assert.Equal(currentDecade.ToString(), arc.GetAttribute("data-current-decade"));

    for (var bead = 0; bead < 11; bead++)
    {
      var element = cut.Find($"[data-bead-index=\"{bead}\"]");
      var expected = bead < currentBead ? "prayed"
        : bead == currentBead ? "current"
        : "pending";
      Assert.Equal(expected, element.GetAttribute("data-state"));
    }

    var decadeCurrent = cut.Find($"[data-decade=\"{currentDecade}\"]");
    Assert.Equal("current", decadeCurrent.GetAttribute("data-state"));
  }
}