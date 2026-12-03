using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.SharedKernel;

/// <summary>
/// Formatação de data litúrgica em português do Brasil.
/// </summary>
public sealed class LiturgicalDateTextTests
{
  [Fact]
  public void Format_december_first_2026_has_no_leading_zero()
  {
    var date = new DateOnly(2026, 12, 1);

    Assert.Equal("1 de dezembro de 2026", LiturgicalDateText.Format(date));
  }

  [Fact]
  public void Format_december_tenth_2026()
  {
    var date = new DateOnly(2026, 12, 10);

    Assert.Equal("10 de dezembro de 2026", LiturgicalDateText.Format(date));
  }

  [Theory]
  [InlineData(1, "janeiro")]
  [InlineData(2, "fevereiro")]
  [InlineData(3, "março")]
  [InlineData(4, "abril")]
  [InlineData(5, "maio")]
  [InlineData(6, "junho")]
  [InlineData(7, "julho")]
  [InlineData(8, "agosto")]
  [InlineData(9, "setembro")]
  [InlineData(10, "outubro")]
  [InlineData(11, "novembro")]
  [InlineData(12, "dezembro")]
  public void Format_each_month_first_day_uses_portuguese_name(int month, string monthName)
  {
    var date = new DateOnly(2026, month, 1);

    Assert.Equal($"1 de {monthName} de 2026", LiturgicalDateText.Format(date));
  }

  [Fact]
  public void Weekday_december_first_2026_is_capitalized()
  {
    var date = new DateOnly(2026, 12, 1);

    Assert.Equal("Terça-feira", LiturgicalDateText.Weekday(date));
  }

  [Fact]
  public void Weekday_december_tenth_2026_is_capitalized()
  {
    var date = new DateOnly(2026, 12, 10);

    Assert.Equal("Quinta-feira", LiturgicalDateText.Weekday(date));
  }

  [Theory]
  [InlineData(2026, 12, 6, "Domingo")]
  [InlineData(2026, 12, 7, "Segunda-feira")]
  [InlineData(2026, 12, 1, "Terça-feira")]
  [InlineData(2026, 12, 2, "Quarta-feira")]
  [InlineData(2026, 12, 3, "Quinta-feira")]
  [InlineData(2026, 12, 4, "Sexta-feira")]
  [InlineData(2026, 12, 5, "Sábado")]
  public void Weekday_each_day_of_week(int year, int month, int day, string expected)
  {
    var date = new DateOnly(year, month, day);

    Assert.Equal(expected, LiturgicalDateText.Weekday(date));
  }
}