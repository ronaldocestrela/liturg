using Bunit;
using Liturg.UI.Razor.Components;
using Xunit;

namespace Liturg.Tests.Ui;

/// <summary>
/// Painel de conflito de sincronização.
/// </summary>
public sealed class SyncConflictPanelTests
{
  /// <summary>
  /// Mostra as duas cópias.
  /// </summary>
  [Fact]
  public void Mostra_copias_em_conflito()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<SyncConflictPanel>(parameters => parameters
      .Add(p => p.IsVisible, true)
      .Add(p => p.DocumentTitle, "Favoritos")
      .Add(p => p.DeviceSummary, "pai_nosso")
      .Add(p => p.AccountSummary, "salve_rainha"));

    Assert.Contains("Neste aparelho", cut.Markup);
    Assert.Contains("pai_nosso", cut.Markup);
    Assert.Contains("salve_rainha", cut.Markup);
  }
}