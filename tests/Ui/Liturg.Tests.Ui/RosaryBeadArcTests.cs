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

  [Fact]
  public void Arco_com_indice_negativo_e_dezena_zero_deixa_tudo_pendente()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<RosaryBeadArc>(parameters => parameters
      .Add(p => p.CurrentBeadIndex, -1)
      .Add(p => p.CurrentDecade, 0));

    for (var bead = 0; bead < 11; bead++)
    {
      Assert.Equal("pending", cut.Find($"[data-bead-index=\"{bead}\"]").GetAttribute("data-state"));
    }

    for (var decade = 1; decade <= 5; decade++)
    {
      Assert.Equal("pending", cut.Find($"[data-decade=\"{decade}\"]").GetAttribute("data-state"));
    }
  }

  [Fact]
  public void Arco_na_decima_ave_maria_marca_pai_nosso_e_nove_aves_como_rezadas_e_decima_como_atual()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<RosaryBeadArc>(parameters => parameters
      .Add(p => p.CurrentBeadIndex, 10)
      .Add(p => p.CurrentDecade, 1));

    for (var bead = 0; bead < 10; bead++)
    {
      Assert.Equal("prayed", cut.Find($"[data-bead-index=\"{bead}\"]").GetAttribute("data-state"));
    }

    Assert.Equal("current", cut.Find("[data-bead-index=\"10\"]").GetAttribute("data-state"));
  }

  [Fact]
  public void Arco_no_gloria_e_encerramento_marca_todas_as_onze_contas_como_rezadas()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<RosaryBeadArc>(parameters => parameters
      .Add(p => p.CurrentBeadIndex, 11)
      .Add(p => p.CurrentDecade, 6));

    for (var bead = 0; bead < 11; bead++)
    {
      Assert.Equal("prayed", cut.Find($"[data-bead-index=\"{bead}\"]").GetAttribute("data-state"));
    }

    for (var decade = 1; decade <= 5; decade++)
    {
      Assert.Equal("done", cut.Find($"[data-decade=\"{decade}\"]").GetAttribute("data-state"));
    }
  }
}