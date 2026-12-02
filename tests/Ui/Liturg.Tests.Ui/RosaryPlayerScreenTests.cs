using Bunit;
using Microsoft.AspNetCore.Components;
using Liturg.UI.Razor.Models;
using Liturg.UI.Razor.Screens;

namespace Liturg.Tests.Ui;

/// <summary>
/// Controles do player disparam callbacks.
/// </summary>
public sealed class RosaryPlayerScreenTests
{
  /// <summary>
  /// Avançar dispara evento.
  /// </summary>
  [Fact]
  public void Forward_button_invokes_callback()
  {
    using var ctx = new BunitContext();
    var invoked = false;
    var model = new RosaryPlayerScreenModel("Seção", "Texto", 0, 1, 10, 1);

    var cut = ctx.Render<RosaryPlayerScreen>(parameters =>
    {
      parameters.Add(p => p.Model, model);
      parameters.Add(p => p.OnForward, EventCallback.Factory.Create(ctx.Renderer, () => invoked = true));
    });

    cut.FindAll("button.player-btn-primary")[0].Click();
    Assert.True(invoked);
  }
}