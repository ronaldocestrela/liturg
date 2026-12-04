using Liturg.Client.Shared.Services;
using Liturg.Modules.Rosary.Domain;

namespace Liturg.Tests.Unit.Rosary;

public sealed class RosaryPlayerUiTests
{
  private static RosaryScriptLoadResult BuildScript(RosaryKind kind, MysterySetId set = MysterySetId.Gozosos)
  {
    var steps = RosaryScript.Build(kind, set);
    return new RosaryScriptLoadResult(kind.ToString(), kind.ToString(), set, steps);
  }

  [Fact]
  public void Santo_Terco_mapeia_introducao_com_contas_e_dezenas_pendentes()
  {
    var script = BuildScript(RosaryKind.SantoTerco);

    for (var i = 0; i < 7; i++)
    {
      var progress = RosaryProgress.Start(RosaryKind.SantoTerco, MysterySetId.Gozosos)
        .TryAt(i, script.Steps.Count).Value;
      var model = RosaryPlayerUi.ToScreenModel(script, progress);

      Assert.Equal(-1, model.CurrentBeadIndex);
      Assert.Equal(0, model.CurrentDecade);
    }
  }

  [Fact]
  public void Santo_Terco_mapeia_misterio_pai_nosso_dez_ave_marias_e_gloria_sem_deslocamento()
  {
    var script = BuildScript(RosaryKind.SantoTerco);
    // 1º Mistério começa no índice 7:
    // 7 = MysteryAnnounce, 8 = DecadePater, 9..18 = DecadeAve (1..10), 19 = DecadeGlory
    var expected = new (int StepIndex, int BeadIndex, int Decade)[]
    {
      (7, -1, 1),   // Anúncio do 1º Mistério
      (8, 0, 1),    // Pai-Nosso (conta grande)
      (9, 1, 1),    // 1ª Ave-Maria
      (10, 2, 1),   // 2ª Ave-Maria
      (11, 3, 1),   // 3ª Ave-Maria
      (12, 4, 1),   // 4ª Ave-Maria
      (13, 5, 1),   // 5ª Ave-Maria
      (14, 6, 1),   // 6ª Ave-Maria
      (15, 7, 1),   // 7ª Ave-Maria
      (16, 8, 1),   // 8ª Ave-Maria
      (17, 9, 1),   // 9ª Ave-Maria
      (18, 10, 1),  // 10ª Ave-Maria
      (19, 11, 1),  // Glória ao Pai e Ó Meu Jesus
    };

    foreach (var (stepIndex, expectedBead, expectedDecade) in expected)
    {
      var progress = RosaryProgress.Start(RosaryKind.SantoTerco, MysterySetId.Gozosos)
        .TryAt(stepIndex, script.Steps.Count).Value;
      var model = RosaryPlayerUi.ToScreenModel(script, progress);

      Assert.Equal(expectedBead, model.CurrentBeadIndex);
      Assert.Equal(expectedDecade, model.CurrentDecade);
    }
  }

  [Fact]
  public void Santo_Terco_mapeia_encerramento_com_todas_as_contas_rezadas_e_dezenas_concluidas()
  {
    var script = BuildScript(RosaryKind.SantoTerco);
    var closingIndex = script.Steps.Count - 1;
    var progress = RosaryProgress.Start(RosaryKind.SantoTerco, MysterySetId.Gozosos)
      .TryAt(closingIndex, script.Steps.Count).Value;

    var model = RosaryPlayerUi.ToScreenModel(script, progress);

    Assert.Equal(11, model.CurrentBeadIndex);
    Assert.Equal(6, model.CurrentDecade);
  }

  [Theory]
  [InlineData(RosaryKind.DivinaMisericordia)]
  [InlineData(RosaryKind.SaoJose)]
  public void Outros_tercos_alinham_conta_grande_e_dez_contas_pequenas(RosaryKind kind)
  {
    var script = BuildScript(kind);
    var firstPaterIndex = script.Steps
      .Select((step, idx) => (step, idx))
      .First(x => x.step.BeadKind == BeadKind.DecadePater).idx;

    var paterProgress = RosaryProgress.Start(kind, MysterySetId.Gozosos)
      .TryAt(firstPaterIndex, script.Steps.Count).Value;
    var paterModel = RosaryPlayerUi.ToScreenModel(script, paterProgress);
    Assert.Equal(0, paterModel.CurrentBeadIndex);
    Assert.Equal(1, paterModel.CurrentDecade);

    var firstAveProgress = RosaryProgress.Start(kind, MysterySetId.Gozosos)
      .TryAt(firstPaterIndex + 1, script.Steps.Count).Value;
    var firstAveModel = RosaryPlayerUi.ToScreenModel(script, firstAveProgress);
    Assert.Equal(1, firstAveModel.CurrentBeadIndex);

    var tenthAveProgress = RosaryProgress.Start(kind, MysterySetId.Gozosos)
      .TryAt(firstPaterIndex + 10, script.Steps.Count).Value;
    var tenthAveModel = RosaryPlayerUi.ToScreenModel(script, tenthAveProgress);
    Assert.Equal(10, tenthAveModel.CurrentBeadIndex);
  }
}
