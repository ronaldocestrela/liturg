using Liturg.Modules.Rosary.Domain;

namespace Liturg.Tests.Unit.Rosary;

public sealed class MysterySetForDateTests
{
  [Theory]
  [InlineData("2026-11-30", MysterySetId.Gozosos)]
  [InlineData("2026-12-01", MysterySetId.Dolorosos)]
  [InlineData("2026-12-02", MysterySetId.Gloriosos)]
  [InlineData("2026-12-03", MysterySetId.Luminosos)]
  [InlineData("2026-12-04", MysterySetId.Dolorosos)]
  [InlineData("2026-12-05", MysterySetId.Gozosos)]
  [InlineData("2026-12-06", MysterySetId.Gloriosos)]
  public void Semana_de_referencia_mapeia_conjunto_por_dia_da_semana(string yyyyMmDd, MysterySetId expected)
  {
    var date = DateOnly.Parse(yyyyMmDd);
    var set = MysterySetForDate.Resolve(date);
    Assert.Equal(expected, set);
  }
}