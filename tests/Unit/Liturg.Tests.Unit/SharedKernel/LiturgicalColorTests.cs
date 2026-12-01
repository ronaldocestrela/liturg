using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.SharedKernel;

/// <summary>
/// Normalização da cor litúrgica a partir do texto da API pública.
/// </summary>
public sealed class LiturgicalColorTests
{
  [Theory]
  [InlineData(null, "Verde")]
  [InlineData("", "Verde")]
  [InlineData("   ", "Verde")]
  [InlineData("dourado", "Branco")]
  [InlineData("DOURADO", "Branco")]
  [InlineData("violeta", "Roxo")]
  [InlineData("branco com rosa", "Branco")]
  public void FromRaw_matches_prototype_order(string? raw, string expectedName)
  {
    Assert.Equal(expectedName, LiturgicalColor.FromRaw(raw).DisplayName);
  }

  [Fact]
  public void Badge_hex_matches_agents_md()
  {
    Assert.Equal("#2A6647", LiturgicalColor.Verde.BadgeHex);
    Assert.Equal("#5D347A", LiturgicalColor.Roxo.BadgeHex);
    Assert.Equal("#C59B38", LiturgicalColor.Branco.BadgeHex);
    Assert.Equal("#9F1D2C", LiturgicalColor.Vermelho.BadgeHex);
    Assert.Equal("#B55D77", LiturgicalColor.Rosa.BadgeHex);
  }
}