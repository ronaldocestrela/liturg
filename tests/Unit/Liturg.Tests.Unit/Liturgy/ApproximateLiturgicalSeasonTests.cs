using Liturg.Modules.Liturgy.Domain;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Liturgy;

public sealed class ApproximateLiturgicalSeasonTests
{
  [Theory]
  [InlineData(2026, 11, 29, "Tempo do Advento", "Roxo")]
  [InlineData(2026, 12, 24, "Tempo do Advento", "Roxo")]
  [InlineData(2026, 12, 25, "Tempo do Natal", "Branco")]
  [InlineData(2027, 1, 12, "Tempo do Natal", "Branco")]
  [InlineData(2027, 1, 13, "Tempo Comum", "Verde")]
  [InlineData(2026, 4, 10, "Tempo da Quaresma", "Roxo")]
  [InlineData(2026, 4, 11, "Tempo Pascal", "Branco")]
  [InlineData(2026, 5, 24, "Tempo Pascal", "Branco")]
  [InlineData(2026, 5, 25, "Tempo Comum", "Verde")]
  [InlineData(2026, 6, 15, "Tempo Comum", "Verde")]
  public void Detect_respeita_bordas_do_protótipo(int year, int month, int day, string label, string colorName)
  {
    var season = ApproximateLiturgicalSeason.Detect(new DateOnly(year, month, day));

    Assert.Equal(label, season.Label);
    Assert.Equal(colorName, season.Color.DisplayName);
  }
}