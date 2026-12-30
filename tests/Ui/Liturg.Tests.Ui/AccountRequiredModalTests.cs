using Bunit;
using Liturg.UI.Razor.Components;
using Liturg.UI.Razor.Models;
using Liturg.UI.Razor.Samples;
using Liturg.UI.Razor.Screens;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace Liturg.Tests.Ui;

/// <summary>
/// Testes bUnit para o modal de recurso exclusivo para usuários logados, modo inicial da tela de conta e CTA de conclusão do terço.
/// </summary>
public sealed class AccountRequiredModalTests
{
  /// <summary>
  /// Quando fechado, o modal não renderiza overlay no DOM.
  /// </summary>
  [Fact]
  public void AccountRequiredModal_fechado_nao_renderiza_overlay()
  {
    using var ctx = new BunitContext();

    var cut = ctx.Render<AccountRequiredModal>(p => p
      .Add(x => x.Model, new AccountRequiredModalModel(false, AccountRequiredActionKind.LiturgyCompletion)));

    Assert.Empty(cut.FindAll("[data-account-required-modal=\"true\"]"));
  }

  /// <summary>
  /// Quando aberto, exibe copy contextual, benefícios e dispara callbacks de criar conta, entrar e fechar.
  /// </summary>
  [Theory]
  [InlineData(AccountRequiredActionKind.LiturgyCompletion, "registrar sua leitura")]
  [InlineData(AccountRequiredActionKind.PrayerCompletion, "registrar sua oração")]
  [InlineData(AccountRequiredActionKind.PrayerFavorite, "favoritar orações")]
  [InlineData(AccountRequiredActionKind.RosaryCompletion, "registrar este terço")]
  public void AccountRequiredModal_exibe_copy_contextual_e_dispara_acoes(
    AccountRequiredActionKind kind,
    string expectedTitleFragment)
  {
    using var ctx = new BunitContext();
    var registerClicked = false;
    var signInClicked = false;
    var closeCount = 0;

    var cut = ctx.Render<AccountRequiredModal>(p => p
      .Add(x => x.Model, new AccountRequiredModalModel(true, kind, "Item"))
      .Add(x => x.OnRegister, () => registerClicked = true)
      .Add(x => x.OnSignIn, () => signInClicked = true)
      .Add(x => x.OnClose, () => closeCount++));

    Assert.Contains(expectedTitleFragment, cut.Find("#account-required-title").TextContent, StringComparison.OrdinalIgnoreCase);
    Assert.Contains("Calendário Devocional", cut.Markup, StringComparison.Ordinal);

    cut.Find("[data-account-required-action=\"register\"]").Click();
    Assert.True(registerClicked);

    cut.Find("[data-account-required-action=\"signin\"]").Click();
    Assert.True(signInClicked);

    cut.Find("[data-account-required-action=\"dismiss\"]").Click();
    cut.Find("[data-account-required-action=\"close\"]").Click();
    cut.Find("[data-account-required-modal=\"true\"]").KeyDown(new KeyboardEventArgs { Key = "Escape" });
    Assert.Equal(3, closeCount);
  }

  /// <summary>
  /// AccountScreen abre diretamente no formulário de criação de conta e exibe o banner de ação pendente.
  /// </summary>
  [Fact]
  public void AccountScreen_abre_em_modo_cadastro_e_exibe_banner_pendente()
  {
    using var ctx = new BunitContext();
    const string notice = "Entre ou crie sua conta gratuita para registrar automaticamente esta oração como rezada.";

    var cut = ctx.Render<AccountScreen>(p => p
      .Add(x => x.Model, new AccountScreenModel(
        IsAuthenticated: false,
        PreferRegisterMode: true,
        PendingActionNotice: notice)));

    var banner = cut.Find("[data-account-pending-banner=\"true\"]");
    Assert.Contains(notice, banner.TextContent, StringComparison.Ordinal);
    Assert.NotNull(cut.Find("[data-account-action=\"submit-register\"]"));
  }

  /// <summary>
  /// Na tela de Terço concluído para visitante, exibe CTA para criar conta e salvar no histórico.
  /// </summary>
  [Fact]
  public void RosaryPlayerScreen_concluido_exibe_cta_criar_conta_para_visitante()
  {
    using var ctx = new BunitContext();
    var prompted = false;

    var cut = ctx.Render<RosaryPlayerScreen>(p => p
      .Add(x => x.Model, UiSampleData.RosaryPlayer)
      .Add(x => x.IsCompleted, true)
      .Add(x => x.ShowSaveCompletionPrompt, true)
      .Add(x => x.OnSaveCompletionRequested, () => prompted = true));

    var cta = cut.Find("[data-rosary-action=\"save-completion\"]");
    Assert.Contains("Criar conta para salvar no histórico", cta.TextContent, StringComparison.Ordinal);
    cta.Click();
    Assert.True(prompted);
  }
}
