using Bunit;
using Liturg.UI.Razor.Components;
using Liturg.UI.Razor.Models;
using Xunit;

namespace Liturg.Tests.Ui;

/// <summary>
/// Testes de interface do modal de congratulação ao alcançar uma conquista.
/// </summary>
public sealed class AchievementCelebrationModalTests
{
  private static AccountAchievementModel SampleAchievement() => new(
    Id: "primeiro-terco",
    Title: "Primeiro Terço",
    Description: "Conclua seu primeiro terço guiado completo no LITURG.",
    CurrentProgress: 1,
    TargetProgress: 1,
    IsUnlocked: true,
    StatusLabel: "Alcançada",
    UnlockedAtLabel: "Alcançada em 7 de dezembro de 2026");

  /// <summary>
  /// Renderiza diálogo acessível com título da conquista, parabenização sóbria, descrição, data e divisor sagrado.
  /// </summary>
  [Fact]
  public void Renderiza_modal_acessivel_com_detalhes_da_conquista()
  {
    using var ctx = new BunitContext();

    var cut = ctx.Render<AchievementCelebrationModal>(parameters => parameters
      .Add(p => p.Achievement, SampleAchievement()));

    var dialog = cut.Find("[role=\"dialog\"]");
    Assert.Equal("true", dialog.GetAttribute("aria-modal"));
    Assert.Contains("CONQUISTA ALCANÇADA", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("Primeiro Terço", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("Parabéns", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("Conclua seu primeiro terço guiado completo no LITURG.", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("Alcançada em 7 de dezembro de 2026", cut.Markup, StringComparison.Ordinal);
    Assert.NotNull(cut.Find(".sacred-divider"));
    Assert.NotNull(cut.Find(".achievement-modal-celestial[aria-hidden=\"true\"]"));
    Assert.NotNull(cut.Find(".achievement-modal-rays"));
    Assert.NotNull(cut.Find(".achievement-modal-glow"));
    Assert.Equal(2, cut.FindAll(".achievement-modal-halo").Count);
    Assert.Contains("Continuar", cut.Find("[data-achievement-modal-action=\"dismiss\"]").TextContent, StringComparison.Ordinal);
  }

  /// <summary>
  /// Quando há múltiplas conquistas na fila, exibe contador e botão Próxima conquista até a última.
  /// </summary>
  [Fact]
  public void Exibe_contador_e_proxima_conquista_quando_ha_fila()
  {
    using var ctx = new BunitContext();

    var cut = ctx.Render<AchievementCelebrationModal>(parameters => parameters
      .Add(p => p.Achievement, SampleAchievement())
      .Add(p => p.CurrentIndex, 1)
      .Add(p => p.TotalCount, 2));

    Assert.Contains("1 de 2", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("Próxima conquista", cut.Find("[data-achievement-modal-action=\"dismiss\"]").TextContent, StringComparison.Ordinal);
  }

  /// <summary>
  /// Aciona OnDismiss ao clicar em Continuar, no botão fechar ou no backdrop, e OnViewAchievements ao clicar em Ver conquistas.
  /// </summary>
  [Fact]
  public void Aciona_callbacks_ao_fechar_e_ver_conquistas()
  {
    using var ctx = new BunitContext();
    var dismissed = 0;
    var viewed = 0;

    var cut = ctx.Render<AchievementCelebrationModal>(parameters => parameters
      .Add(p => p.Achievement, SampleAchievement())
      .Add(p => p.OnDismiss, () => dismissed++)
      .Add(p => p.OnViewAchievements, () => viewed++));

    cut.Find("[data-achievement-modal-action=\"dismiss\"]").Click();
    cut.Find("[data-achievement-modal-action=\"close\"]").Click();
    cut.Find(".achievement-modal-overlay").Click();
    cut.Find("[data-achievement-modal-action=\"view-all\"]").Click();

    Assert.Equal(3, dismissed);
    Assert.Equal(1, viewed);
  }
}
