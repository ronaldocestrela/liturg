using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;

namespace Liturg.Tests.Unit.Client;

/// <summary>
/// Testes unitários da política de rotas e elegibilidade de exibição do Google AdSense (ADR-0058 / Política 10502938).
/// </summary>
public sealed class AdEligibilityTests
{
  [Theory]
  [InlineData("/")]
  [InlineData("/liturgia")]
  [InlineData("/liturgia/2026-12-31")]
  [InlineData("/oracoes")]
  [InlineData("/oracoes/pai-nosso")]
  [InlineData("/tercos")]
  [InlineData("/biblia")]
  [InlineData("https://liturg.app/oracoes/ave-maria?origem=busca")]
  [InlineData("/LITURGIA/")]
  public void AdRoutePolicy_allows_editorial_content_routes(string route)
  {
    Assert.True(AdRoutePolicy.IsRouteAllowed(route));
  }

  [Theory]
  [InlineData("/tercos/santo-terco")]
  [InlineData("/tercos/misericordia")]
  [InlineData("/assistente")]
  [InlineData("/conta")]
  [InlineData("/login")]
  [InlineData("/configuracoes")]
  [InlineData("/ajustes")]
  [InlineData("/erro")]
  [InlineData("/Error")]
  [InlineData("/not-found")]
  [InlineData("/preview")]
  [InlineData("/privacidade")]
  [InlineData("/termos")]
  [InlineData("/sobre")]
  [InlineData("/contato")]
  [InlineData("/rota-desconhecida")]
  [InlineData("")]
  [InlineData(null)]
  public void AdRoutePolicy_blocks_non_editorial_interactive_and_system_routes(string? route)
  {
    Assert.False(AdRoutePolicy.IsRouteAllowed(route));
  }

  [Fact]
  public void Evaluator_returns_true_only_when_all_policy_conditions_hold()
  {
    var request = new AdSlotEvaluationRequest(
      AdSlotKeys.LiturgyFooter,
      "/liturgia",
      IsContentLoaded: true,
      HasMeaningfulContent: true,
      IsPageOffline: false);

    Assert.True(AdEligibilityEvaluator.CanRenderSlot(
      isWebHost: true,
      hasAnalyticsConsent: true,
      isPremiumUser: false,
      isOnline: true,
      publisherId: "ca-pub-6538169713515319",
      slotId: "1234567890",
      request: request));
  }

  [Theory]
  [InlineData(false, true, false, true, "ca-pub-1", "123", "/liturgia", true, true, false)] // Mobile / SSR
  [InlineData(true, false, false, true, "ca-pub-1", "123", "/liturgia", true, true, false)] // Sem consentimento LGPD
  [InlineData(true, true, true, true, "ca-pub-1", "123", "/liturgia", true, true, false)]   // Assinante pago
  [InlineData(true, true, false, false, "ca-pub-1", "123", "/liturgia", true, true, false)] // Navegador offline
  [InlineData(true, true, false, true, "ca-pub-1", "123", "/liturgia", true, true, true)]   // Página em fallback offline
  [InlineData(true, true, false, true, "ca-pub-1", "123", "/liturgia", false, true, false)] // Loading
  [InlineData(true, true, false, true, "ca-pub-1", "123", "/liturgia", true, false, false)] // Estado vazio ou erro
  [InlineData(true, true, false, true, "ca-pub-1", "123", "/conta", true, true, false)]     // Rota bloqueada
  [InlineData(true, true, false, true, "", "123", "/liturgia", true, true, false)]          // Sem PublisherId
  [InlineData(true, true, false, true, "ca-pub-1", "", "/liturgia", true, true, false)]     // Sem SlotId configurado
  public void Evaluator_returns_false_when_any_condition_fails(
    bool isWebHost,
    bool hasConsent,
    bool isPremium,
    bool isOnline,
    string publisherId,
    string slotId,
    string path,
    bool isLoaded,
    bool hasContent,
    bool isPageOffline)
  {
    var request = new AdSlotEvaluationRequest(
      AdSlotKeys.LiturgyFooter,
      path,
      isLoaded,
      hasContent,
      isPageOffline);

    Assert.False(AdEligibilityEvaluator.CanRenderSlot(
      isWebHost,
      hasConsent,
      isPremium,
      isOnline,
      publisherId,
      slotId,
      request));
  }

  [Fact]
  public void NullAdService_never_allows_web_ads()
  {
    var sut = new NullAdService();
    var request = new AdSlotEvaluationRequest(AdSlotKeys.PrayersListFooter, "/oracoes", true, true);

    Assert.False(sut.IsWebHost);
    Assert.False(sut.CanShowWebAds);
    Assert.Null(sut.ResolveSlotId(AdSlotKeys.PrayersListFooter));
    Assert.False(sut.CanRenderSlot(request));
  }
}
