using Bunit;
using Liturg.UI.Razor.Models;
using Liturg.UI.Razor.Screens;

namespace Liturg.Tests.Ui;

/// <summary>
/// Estado vazio na lista de orações.
/// </summary>
public sealed class PrayersListScreenTests
{
  [Fact]
  public void Lista_vazia_mostra_estado_vazio()
  {
    var model = new PrayersListScreenModel(
      SearchQuery: "xyz",
      SelectedCategoryId: "TODAS",
      CategoryChips: [new CategoryChipModel("TODAS", "Todas")],
      Items: []);

    using var ctx = new BunitContext();
    var cut = ctx.Render<PrayersListPreviewScreen>(parameters => parameters
      .Add(p => p.Model, model));

    cut.Find("[data-testid=\"empty-state\"]");
    Assert.DoesNotContain("list-card-title", cut.Markup, StringComparison.Ordinal);
  }
}