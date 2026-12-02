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
  /// Inclui a assinatura do produto.
  /// </summary>
  [Fact]
  public void Build_appends_share_signature()
  {
    var liturgy = SampleLiturgy();
    var text = LiturgyShareText.Build(liturgy, "evangelho");
    Assert.EndsWith(ProductMark.ShareSignature, text);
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