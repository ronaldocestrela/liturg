using Liturg.Client.Shared.ApiContracts;
using Liturg.Client.Shared.Services;
using Liturg.UI.Razor;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Montagem de texto de compartilhamento da liturgia.
/// </summary>
public sealed class LiturgyShareTextTests
{
  /// <summary>
  /// Inclui o rodapé com CTA contextual da Liturgia Diária e link oficial.
  /// </summary>
  [Fact]
  public void Build_appends_liturgy_cta_and_app_url()
  {
    var liturgy = SampleLiturgy();
    var text = LiturgyShareText.Build(liturgy, "evangelho");
    Assert.EndsWith(ProductMark.LiturgyShareFooter, text);
    Assert.Contains("Acompanhe a Liturgia Diária no LITURG", text);
    Assert.Contains(ProductMark.AppUrl, text);
  }

  private static LiturgyDayJson SampleLiturgy() =>
    new(
      "2026-06-07",
      "7 de junho de 2026",
      "Domingo",
      "Domingo",
      new LiturgyColorJson("Verde", "#2A6647"),
      new LiturgyReadingJson("Gn 1", "T", "Texto"),
      new LiturgyPsalmJson("Sl", "R", "Salmo"),
      null,
      new LiturgyReadingJson("Jo", "Ev", "Evangelho"),
      new LiturgyPrayersJson("", "Coleta", "", "", ""),
      "",
      "AoVivo");
}