using Liturg.Modules.Rosary.Application;
using Liturg.Modules.Rosary.Domain;
using Liturg.Modules.Rosary.Infrastructure;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Rosary;

public sealed class GetRosaryScriptTests
{
  private readonly GetRosaryScript _useCase = new(new EmbeddedRosaryCatalog());

  [Fact]
  public void Quinta_com_data_resolve_Luminosos()
  {
    var date = new DateOnly(2026, 12, 3);
    var result = _useCase.Execute(RosaryKind.SantoTerco, date, null);
    Assert.True(result.IsSuccess);
    Assert.Equal("LUMINOSOS", result.Value.MysterySet!.Id);
    Assert.Equal(73, result.Value.Steps.Count);
  }

  [Fact]
  public void Santo_Terco_com_conjunto_explicito_ignora_data()
  {
    var result = _useCase.Execute(RosaryKind.SantoTerco, null, MysterySetId.Dolorosos);
    Assert.True(result.IsSuccess);
    Assert.Equal("DOLOROSOS", result.Value.MysterySet!.Id);
  }

  [Fact]
  public void Sem_data_nem_conjunto_falha()
  {
    var result = _useCase.Execute(RosaryKind.SantoTerco, null, null);
    Assert.True(result.IsFailure);
    Assert.Equal(RosaryErrors.DateRequired.Code, result.Error.Code);
  }

  [Fact]
  public void Misericordia_com_conjunto_falha()
  {
    var result = _useCase.Execute(RosaryKind.DivinaMisericordia, new DateOnly(2026, 12, 3), MysterySetId.Gozosos);
    Assert.True(result.IsFailure);
    Assert.Equal(RosaryErrors.MysterySetNotApplicable.Code, result.Error.Code);
  }

  [Fact]
  public void Misericordia_com_data_retorna_60_passos()
  {
    var result = _useCase.Execute(RosaryKind.DivinaMisericordia, new DateOnly(2026, 12, 3), null);
    Assert.True(result.IsSuccess);
    Assert.Null(result.Value.MysterySet);
    Assert.Equal(60, result.Value.Steps.Count);
  }
}