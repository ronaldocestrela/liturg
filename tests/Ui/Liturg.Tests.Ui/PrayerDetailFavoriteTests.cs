using Bunit;
using Liturg.UI.Razor.Screens;
using Xunit;

namespace Liturg.Tests.Ui;

/// <summary>
/// Favorito na tela de oração.
/// </summary>
public sealed class PrayerDetailFavoriteTests
{
  /// <summary>
  /// Marca botão quando favorita.
  /// </summary>
  [Fact]
  public void Botao_marca_favorita()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<PrayerDetailScreen>(parameters => parameters
      .Add(p => p.Kicker, "Essenciais")
      .Add(p => p.Title, "Pai-Nosso")
      .Add(p => p.Text, "Pai nosso...")
      .Add(p => p.ShowFavoriteToggle, true)
      .Add(p => p.IsFavorite, true));

    var button = cut.Find(".prayer-detail-actions button");
    Assert.Contains("Favorita", button.TextContent);
    Assert.Contains("settings-chip-selected", button.ClassList);
  }
}