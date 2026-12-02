using Liturg.Modules.Rosary.Domain;

namespace Liturg.Tests.Unit.Rosary;

public sealed class RosaryScriptTests
{
  [Fact]
  public void Santo_Terco_tem_73_passos()
  {
    var steps = RosaryScript.Build(RosaryKind.SantoTerco, MysterySetId.Luminosos);
    Assert.Equal(73, steps.Count);
    Assert.Equal(Enumerable.Range(0, 73), steps.Select(s => s.Index));
  }

  [Fact]
  public void Misericordia_tem_60_passos_sem_misterios_marianos()
  {
    var steps = RosaryScript.Build(RosaryKind.DivinaMisericordia, MysterySetId.Gozosos);
    Assert.Equal(60, steps.Count);
    Assert.DoesNotContain(steps, s => s.BeadKind == BeadKind.MysteryAnnounce);
    Assert.DoesNotContain(steps, s => s.BeadKind == BeadKind.DecadeGlory);
    Assert.All(steps, s => Assert.Null(s.Mystery));
  }

  [Fact]
  public void Sao_Jose_tem_63_passos_sem_misterios_marianos()
  {
    var steps = RosaryScript.Build(RosaryKind.SaoJose, MysterySetId.Gozosos);
    Assert.Equal(63, steps.Count);
    Assert.DoesNotContain(steps, s => s.BeadKind == BeadKind.MysteryAnnounce);
    Assert.All(steps, s => Assert.Null(s.Mystery));
  }

  [Fact]
  public void Santo_Terco_possui_cinco_dezenas_com_anuncio_de_misterio()
  {
    var steps = RosaryScript.Build(RosaryKind.SantoTerco, MysterySetId.Gozosos);
    var announces = steps.Where(s => s.BeadKind == BeadKind.MysteryAnnounce).ToList();
    Assert.Equal(5, announces.Count);
    Assert.Equal(new[] { 1, 2, 3, 4, 5 }, announces.Select(a => a.Mystery!.Number));
    Assert.Contains(steps, s =>
      s.PrayerText.Contains("Pelo sinal da Santa Cruz", StringComparison.Ordinal));
    Assert.Contains(steps, s =>
      s.PrayerText.Contains("Ó meu Jesus, perdoai-nos", StringComparison.Ordinal));
  }

  [Fact]
  public void Quinta_feira_Luminosos_anuncia_batismo_no_Jordao()
  {
    var steps = RosaryScript.Build(RosaryKind.SantoTerco, MysterySetId.Luminosos);
    var firstMystery = steps.First(s => s.BeadKind == BeadKind.MysteryAnnounce);
    Assert.Equal("O Batismo de Jesus no rio Jordão", firstMystery.Mystery!.Title);
  }

  [Fact]
  public void Introducao_do_Santo_Terco_segue_especies_de_conta_do_prototipo()
  {
    var intro = RosaryScript.Build(RosaryKind.SantoTerco, MysterySetId.Dolorosos)
      .Take(7)
      .Select(s => s.BeadKind)
      .ToList();
    Assert.Equal(
      new[]
      {
        BeadKind.IntroCross,
        BeadKind.IntroCross,
        BeadKind.IntroBead,
        BeadKind.IntroBead,
        BeadKind.IntroBead,
        BeadKind.IntroBead,
        BeadKind.IntroBead
      },
      intro);
  }
}