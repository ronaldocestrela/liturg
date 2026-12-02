using Bunit;
using Liturg.UI.Razor.Components;
using Liturg.UI.Razor.Theme;

namespace Liturg.Tests.Ui;

/// <summary>
/// Interruptor de háptica no painel de ajustes.
/// </summary>
public sealed class SettingsPanelHapticsTests
{
  /// <summary>
  /// Sem suporte do host, o interruptor não aparece.
  /// </summary>
  [Fact]
  public void Haptics_toggle_hidden_when_not_supported()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<SettingsPanel>(parameters => parameters
      .Add(p => p.ShowHapticsToggle, false)
      .Add(p => p.SelectedScale, 1.0m)
      .Add(p => p.SelectedAppearance, LiturgAppearance.Pergaminho));

    Assert.DoesNotContain("Vibração ao avançar", cut.Markup);
  }

  /// <summary>
  /// Com suporte, exibe o controle de vibração.
  /// </summary>
  [Fact]
  public void Haptics_toggle_visible_when_supported()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<SettingsPanel>(parameters => parameters
      .Add(p => p.ShowHapticsToggle, true)
      .Add(p => p.HapticsEnabled, true)
      .Add(p => p.SelectedScale, 1.0m)
      .Add(p => p.SelectedAppearance, LiturgAppearance.Pergaminho));

    Assert.Contains("Vibração ao avançar", cut.Markup);
    cut.Find(".settings-switch[role=\"switch\"]");
  }
}