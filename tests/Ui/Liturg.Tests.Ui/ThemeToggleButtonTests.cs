using Bunit;
using Liturg.UI.Razor.Components;
using Liturg.UI.Razor.Theme;
using Microsoft.AspNetCore.Components;

namespace Liturg.Tests.Ui;

/// <summary>
/// Alternância rápida entre Pergaminho e Vigília.
/// </summary>
public sealed class ThemeToggleButtonTests
{
  [Fact]
  public void Sem_cascata_nao_renderiza_botao()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<ThemeToggleButton>();

    Assert.Empty(cut.FindAll("button"));
  }

  [Fact]
  public void Pergaminho_exibe_mensagem_escuro_e_alterna_para_vigilia()
  {
    using var ctx = new BunitContext();
    LiturgAppearance? captured = null;
    var appearanceContext = CreateContext(this, LiturgAppearance.Pergaminho, a => captured = a);

    var cut = RenderWithCascade(ctx, appearanceContext);
    var button = cut.Find("button[aria-label='Ativar modo escuro']");
    button.Click();

    Assert.Equal(LiturgAppearance.Vigilia, captured);
  }

  [Fact]
  public void Vigilia_exibe_mensagem_claro_e_alterna_para_pergaminho()
  {
    using var ctx = new BunitContext();
    LiturgAppearance? captured = null;
    var appearanceContext = CreateContext(this, LiturgAppearance.Vigilia, a => captured = a);

    var cut = RenderWithCascade(ctx, appearanceContext);
    var button = cut.Find("button[aria-label='Ativar modo claro']");
    button.Click();

    Assert.Equal(LiturgAppearance.Pergaminho, captured);
  }

  private static LiturgAppearanceContext CreateContext(
    ThemeToggleButtonTests receiver,
    LiturgAppearance appearance,
    Action<LiturgAppearance> onSelected)
  {
    return new LiturgAppearanceContext
    {
      Appearance = appearance,
      OnAppearanceSelected = EventCallback.Factory.Create<LiturgAppearance>(
        receiver,
        (LiturgAppearance a) =>
        {
          onSelected(a);
          return Task.CompletedTask;
        })
    };
  }

  private static IRenderedComponent<CascadingValue<LiturgAppearanceContext>> RenderWithCascade(
    BunitContext ctx,
    LiturgAppearanceContext appearanceContext)
  {
    return ctx.Render<CascadingValue<LiturgAppearanceContext>>(parameters => parameters
      .Add(p => p.Value, appearanceContext)
      .AddChildContent<ThemeToggleButton>());
  }
}