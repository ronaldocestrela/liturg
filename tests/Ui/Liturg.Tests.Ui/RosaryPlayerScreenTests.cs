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
  [Fact]
  public void Forward_button_invokes_callback()
  {
    using var ctx = new BunitContext();
    var invoked = false;
    var model = new RosaryPlayerScreenModel(
      "Santo Terço",
      2,
      10,
      "Intro",
      "Pai Nosso",
      "Pai Nosso...",
      null,
      0,
      1,
      1,
      true);

    var cut = ctx.Render<RosaryPlayerScreen>(parameters =>
    {
      parameters.Add(p => p.Model, model);
      parameters.Add(p => p.OnForward, EventCallback.Factory.Create(ctx.Renderer, () => invoked = true));
    });

    cut.Find("button.player-btn-next").Click();
    Assert.True(invoked);
  }
}