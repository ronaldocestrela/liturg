using Liturg.Modules.Liturgy.Domain;
using Liturg.UI.Razor;
using Liturg.Web.Client.Services;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Texto de compartilhamento da liturgia.
/// </summary>
public sealed class LiturgyShareTextTests
{
  /// <summary>
  /// Inclui assinatura LITURG (ADR-0001).
  /// </summary>
  [Fact]
  public void Build_ends_with_liturg_signature()
  {
    var liturgy = FallbackLiturgyCatalog.For(new DateOnly(2026, 12, 3));
    var text = LiturgyShareText.Build(liturgy, "evangelho");
    Assert.EndsWith(ProductMark.ShareSignature, text);
    Assert.Contains("Evangelho", text);
  }
}