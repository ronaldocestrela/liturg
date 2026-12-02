using Liturg.UI.Razor.Theme;

namespace Liturg.Tests.Ui;

/// <summary>
/// Regras puras de alternância de aparência.
/// </summary>
public sealed class AppearanceToggleTests
{
  [Theory]
  [InlineData(LiturgAppearance.Pergaminho, LiturgAppearance.Vigilia)]
  [InlineData(LiturgAppearance.Vigilia, LiturgAppearance.Pergaminho)]
  public void Next_alterna_pergaminho_e_vigilia(LiturgAppearance current, LiturgAppearance expected)
  {
    Assert.Equal(expected, AppearanceToggle.Next(current, systemPrefersDark: false));
  }

  [Fact]
  public void Sistema_com_os_claro_grava_vigilia()
  {
    Assert.Equal(LiturgAppearance.Vigilia, AppearanceToggle.Next(LiturgAppearance.Sistema, systemPrefersDark: false));
  }

  [Fact]
  public void Sistema_com_os_escuro_grava_pergaminho()
  {
    Assert.Equal(LiturgAppearance.Pergaminho, AppearanceToggle.Next(LiturgAppearance.Sistema, systemPrefersDark: true));
  }

  [Fact]
  public void AriaLabel_reflete_destino()
  {
    Assert.Equal("Ativar modo escuro", AppearanceToggle.AriaLabel(LiturgAppearance.Pergaminho, false));
    Assert.Equal("Ativar modo claro", AppearanceToggle.AriaLabel(LiturgAppearance.Vigilia, false));
  }
}