using Liturg.Modules.Rosary.Domain;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Rosary;

public sealed class RosaryProgressTests
{
  private const int TotalSteps = 73;

  [Fact]
  public void Inicio_fica_no_indice_zero()
  {
    var progress = RosaryProgress.Start(RosaryKind.SantoTerco, MysterySetId.Luminosos);
    Assert.Equal(0, progress.StepIndex);
    Assert.False(progress.IsCompleted);
  }

  [Theory]
  [InlineData(-1)]
  [InlineData(73)]
  [InlineData(100)]
  public void TryAt_rejeita_indice_fora_do_roteiro(int invalidIndex)
  {
    var progress = RosaryProgress.Start(RosaryKind.SantoTerco, MysterySetId.Luminosos);
    var result = progress.TryAt(invalidIndex, TotalSteps);
    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.Validation, result.Error.ErrorType);
  }

  [Fact]
  public void Advance_no_ultimo_passo_conclui_e_zera_indice_salvo()
  {
    var atLast = RosaryProgress.Start(RosaryKind.SantoTerco, MysterySetId.Luminosos)
      .TryAt(TotalSteps - 1, TotalSteps).Value;
    var advanced = atLast.Advance(TotalSteps);
    Assert.True(advanced.IsCompleted);
    Assert.Equal(0, advanced.StepIndex);
  }

  [Fact]
  public void Retreat_da_conclusao_volta_ao_ultimo_passo()
  {
    var atLast = RosaryProgress.Start(RosaryKind.SantoTerco, MysterySetId.Luminosos)
      .TryAt(TotalSteps - 1, TotalSteps).Value
      .Advance(TotalSteps);
    var retreated = atLast.Retreat(TotalSteps);
    Assert.False(retreated.IsCompleted);
    Assert.Equal(TotalSteps - 1, retreated.StepIndex);
  }

  [Fact]
  public void Advance_ja_concluido_permanece_concluido()
  {
    var completed = RosaryProgress.Start(RosaryKind.SantoTerco, MysterySetId.Luminosos)
      .TryAt(TotalSteps - 1, TotalSteps).Value
      .Advance(TotalSteps);
    var again = completed.Advance(TotalSteps);
    Assert.True(again.IsCompleted);
    Assert.Equal(0, again.StepIndex);
  }

  [Fact]
  public void Retreat_no_indice_zero_permanece_no_zero()
  {
    var start = RosaryProgress.Start(RosaryKind.SantoTerco, MysterySetId.Luminosos);
    var retreated = start.Retreat(TotalSteps);
    Assert.Equal(0, retreated.StepIndex);
    Assert.False(retreated.IsCompleted);
  }
}