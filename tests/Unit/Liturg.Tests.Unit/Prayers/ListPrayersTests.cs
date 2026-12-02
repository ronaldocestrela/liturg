using Liturg.Modules.Prayers.Application;
using Liturg.Modules.Prayers.Domain;
using Liturg.Modules.Prayers.Infrastructure;

namespace Liturg.Tests.Unit.Prayers;

public sealed class ListPrayersTests
{
  private readonly ListPrayers _sut = new(new EmbeddedPrayerRepository());

  [Fact]
  public void Sem_filtros_devolve_dezesseis_orações()
  {
    var result = _sut.Execute(null, null);
    Assert.Equal(16, result.Count);
  }

  [Fact]
  public void Busca_Salve_encontra_salve_rainha()
  {
    var result = _sut.Execute(null, "Salve");
    Assert.Single(result);
    Assert.Equal("salve_rainha", result[0].Id);
  }

  [Fact]
  public void Filtro_marianas_retorna_somente_marianas()
  {
    var result = _sut.Execute(PrayerCategory.Marianas, null);
    Assert.All(result, p => Assert.Equal(PrayerCategory.Marianas, p.Category));
    Assert.Equal(4, result.Count);
  }
}