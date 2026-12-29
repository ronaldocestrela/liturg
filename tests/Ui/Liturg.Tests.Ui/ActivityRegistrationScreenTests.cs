using Bunit;
using Liturg.UI.Razor.Samples;
using Liturg.UI.Razor.Screens;
using Xunit;

namespace Liturg.Tests.Ui;

/// <summary>
/// Testes bUnit para as ações explícitas de registro de leitura diária e oração feita.
/// </summary>
public sealed class ActivityRegistrationScreenTests
{
  /// <summary>
  /// Na tela de Liturgia, exibe o botão de conclusão e dispara OnMarkReadingCompleted ao clicar.
  /// </summary>
  [Fact]
  public void LiturgyScreen_dispara_on_mark_reading_completed()
  {
    using var ctx = new BunitContext();
    var marked = false;

    var cut = ctx.Render<LiturgyScreen>(parameters => parameters
      .Add(p => p.Model, UiSampleData.LiturgyAoVivo)
      .Add(p => p.ShowCompletionAction, true)
      .Add(p => p.IsReadingCompleted, false)
      .Add(p => p.OnMarkReadingCompleted, () => marked = true));

    var button = cut.Find("[data-liturgy-action=\"complete-reading\"]");
    Assert.Contains("Marcar leitura concluída", button.TextContent, StringComparison.Ordinal);
    Assert.False(button.HasAttribute("disabled"));

    button.Click();
    Assert.True(marked);
  }

  /// <summary>
  /// Na tela de detalhe da Oração, exibe o botão de marcar como rezada e bloqueia quando já registrada hoje.
  /// </summary>
  [Fact]
  public void PrayerDetailScreen_dispara_on_mark_as_prayed_e_indica_estado_rezada()
  {
    using var ctx = new BunitContext();
    var marked = false;

    var cut = ctx.Render<PrayerDetailScreen>(parameters => parameters
      .Add(p => p.Kicker, "FUNDAMENTAIS")
      .Add(p => p.Title, "Pai Nosso")
      .Add(p => p.Text, "Pai nosso que estais nos céus...")
      .Add(p => p.ShowPrayedAction, true)
      .Add(p => p.IsPrayedToday, false)
      .Add(p => p.OnMarkAsPrayed, () => marked = true));

    var button = cut.Find("[data-prayer-action=\"mark-prayed\"]");
    Assert.Contains("Marcar como rezada", button.TextContent, StringComparison.Ordinal);
    button.Click();
    Assert.True(marked);

    var doneCut = ctx.Render<PrayerDetailScreen>(parameters => parameters
      .Add(p => p.Kicker, "FUNDAMENTAIS")
      .Add(p => p.Title, "Pai Nosso")
      .Add(p => p.Text, "Pai nosso que estais nos céus...")
      .Add(p => p.ShowPrayedAction, true)
      .Add(p => p.IsPrayedToday, true));

    var doneBtn = doneCut.Find("[data-prayer-action=\"mark-prayed\"]");
    Assert.Contains("Rezada hoje", doneBtn.TextContent, StringComparison.Ordinal);
    Assert.True(doneBtn.HasAttribute("disabled"));
  }

  /// <summary>
  /// Quando ambas as ações estão visíveis, renderiza os botões de marcar como rezada e favoritar na barra de ações.
  /// </summary>
  [Fact]
  public void PrayerDetailScreen_exibe_marcar_como_rezada_e_favoritar_em_prayer_detail_actions()
  {
    using var ctx = new BunitContext();

    var cut = ctx.Render<PrayerDetailScreen>(parameters => parameters
      .Add(p => p.Kicker, "EUCARÍSTICAS")
      .Add(p => p.Title, "Alma de Cristo")
      .Add(p => p.Text, "Alma de Cristo, santificai-me.")
      .Add(p => p.ShowPrayedAction, true)
      .Add(p => p.IsPrayedToday, false)
      .Add(p => p.ShowFavoriteToggle, true)
      .Add(p => p.IsFavorite, false));

    var buttons = cut.FindAll(".prayer-detail-actions button");
    Assert.Equal(2, buttons.Count);
    Assert.Contains("Marcar como rezada", buttons[0].TextContent, StringComparison.Ordinal);
    Assert.Contains("player-btn", buttons[0].ClassList);
    Assert.Contains("player-btn-primary", buttons[0].ClassList);
    Assert.Contains("Favoritar", buttons[1].TextContent, StringComparison.Ordinal);
    Assert.Contains("player-btn", buttons[1].ClassList);
    Assert.Contains("player-btn-outline", buttons[1].ClassList);
  }
}
