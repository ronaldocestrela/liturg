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
}