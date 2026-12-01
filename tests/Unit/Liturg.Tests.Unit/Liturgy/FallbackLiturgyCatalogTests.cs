using Liturg.Modules.Liturgy.Domain;

namespace Liturg.Tests.Unit.Liturgy;

public sealed class FallbackLiturgyCatalogTests
{
  [Fact]
  public void Domingo_no_Advento_tem_segunda_leitura_e_origem_offline()
  {
    var liturgy = FallbackLiturgyCatalog.For(new DateOnly(2026, 11, 29));

    Assert.Equal("2026-11-29", liturgy.DateKey);
    Assert.Equal("29 de novembro de 2026", liturgy.FormattedDate);
    Assert.Equal(LiturgySource.CatalogoOffline, liturgy.Origin);
    Assert.NotNull(liturgy.SecondReading);
    Assert.Equal("Mt 24, 37-44", liturgy.Gospel.Reference);
    Assert.Contains("Tempo do Advento", liturgy.CelebrationTitle);
  }

  [Fact]
  public void Terça_feira_não_tem_segunda_leitura()
  {
    var liturgy = FallbackLiturgyCatalog.For(new DateOnly(2026, 12, 1));

    Assert.Equal(DayOfWeek.Tuesday, new DateOnly(2026, 12, 1).DayOfWeek);
    Assert.Null(liturgy.SecondReading);
    Assert.Equal("Lc 10, 21-24", liturgy.Gospel.Reference);
  }

  [Theory]
  [InlineData(DayOfWeek.Monday, "Mt 8, 5-11")]
  [InlineData(DayOfWeek.Tuesday, "Lc 10, 21-24")]
  [InlineData(DayOfWeek.Wednesday, "Mt 15, 29-37")]
  [InlineData(DayOfWeek.Thursday, "Mt 7, 21.24-27")]
  [InlineData(DayOfWeek.Friday, "Mt 9, 27-31")]
  [InlineData(DayOfWeek.Saturday, "Mt 9, 35-10, 1.6-8")]
  public void Cada_dia_da_semana_preserva_evangelho_do_catálogo(DayOfWeek day, string gospelRef)
  {
    var date = NearestDate(day, new DateOnly(2026, 12, 7));
    var liturgy = FallbackLiturgyCatalog.For(date);
    Assert.Equal(gospelRef, liturgy.Gospel.Reference);
  }

  private static DateOnly NearestDate(DayOfWeek day, DateOnly anchor)
  {
    var offset = ((int)day - (int)anchor.DayOfWeek + 7) % 7;
    return anchor.AddDays(offset);
  }
}