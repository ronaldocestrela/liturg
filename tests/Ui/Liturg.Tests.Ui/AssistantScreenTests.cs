using Bunit;
using Liturg.UI.Razor.Models;
using Liturg.UI.Razor.Screens;
using Liturg.UI.Razor.Theme;

namespace Liturg.Tests.Ui;

/// <summary>
/// Testes de interface (bUnit) da tela do Assistente Bíblico e Catequético (Fase 4).
/// </summary>
public sealed class AssistantScreenTests
{
  [Fact]
  public void Paywall_e_exibido_para_usuario_gratuito_e_bloqueia_envio_de_mensagens()
  {
    using var ctx = new BunitContext();
    var subscribeClicked = false;
    var model = new AssistantScreenModel
    {
      AccessState = AssistantAccessState.Paywall,
      CanStartSubscription = true
    };

    var cut = ctx.Render<AssistantScreen>(parameters => parameters
      .Add(p => p.Model, model)
      .Add(p => p.OnStartSubscription, () => subscribeClicked = true));

    Assert.NotNull(cut.Find("[data-assistant-paywall=\"true\"]"));
    Assert.Empty(cut.FindAll("[data-assistant-input=\"true\"]"));
    Assert.Contains("Bíblia Católica Apostólica Romana", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("Catecismo da Igreja Católica", cut.Markup, StringComparison.Ordinal);

    cut.Find("[data-assistant-subscribe-cta=\"true\"]").Click();
    Assert.True(subscribeClicked);
  }

  [Fact]
  public void Usuario_nao_autenticado_ve_convite_para_entrar_na_conta()
  {
    using var ctx = new BunitContext();
    var model = new AssistantScreenModel
    {
      AccessState = AssistantAccessState.Unauthenticated
    };

    var cut = ctx.Render<AssistantScreen>(parameters => parameters
      .Add(p => p.Model, model));

    var signInLink = cut.Find("[data-assistant-signin-cta=\"true\"]");
    Assert.Equal("/conta", signInLink.GetAttribute("href"));
    Assert.Empty(cut.FindAll("[data-assistant-input=\"true\"]"));
  }

  [Fact]
  public void Assinante_ativo_ve_chat_envia_pergunta_e_pode_interromper_streaming()
  {
    using var ctx = new BunitContext();
    string? sentText = null;
    var cancelled = false;

    var activeModel = new AssistantScreenModel
    {
      AccessState = AssistantAccessState.Active,
      ActiveSessionTitle = "Estudo sobre a Eucaristia",
      SubscriptionPlanLabel = "Assinante LITURG"
    };

    var cut = ctx.Render<AssistantScreen>(parameters => parameters
      .Add(p => p.Model, activeModel)
      .Add(p => p.OnSendMessage, text => sentText = text)
      .Add(p => p.OnCancelStreaming, () => cancelled = true));

    Assert.NotNull(cut.Find("[data-assistant-chat=\"true\"]"));
    Assert.Empty(cut.FindAll("[data-assistant-paywall=\"true\"]"));

    cut.Find("[data-assistant-input=\"true\"]").Input("O que o CIC diz sobre a Eucaristia?");
    cut.Find("form.assistant-composer").Submit();
    Assert.Equal("O que o CIC diz sobre a Eucaristia?", sentText);

    var streamingModel = activeModel with
    {
      IsStreaming = true,
      Messages =
      [
        new AssistantMessageModel(Guid.NewGuid(), true, "O que o CIC diz sobre a Eucaristia?", []),
        new AssistantMessageModel(Guid.NewGuid(), false, "A Eucaristia é fonte e cume...", [], IsStreaming: true)
      ]
    };

    cut.Render(parameters => parameters
      .Add(p => p.Model, streamingModel)
      .Add(p => p.OnCancelStreaming, () => cancelled = true));

    cut.Find("[data-assistant-stop=\"true\"]").Click();
    Assert.True(cancelled);
  }

  [Fact]
  public void Citacoes_biblicas_e_catequeticas_expandem_e_recolhem_trecho_ao_clicar()
  {
    using var ctx = new BunitContext();
    var cicId = Guid.NewGuid();
    var bibleId = Guid.NewGuid();

    var model = new AssistantScreenModel
    {
      AccessState = AssistantAccessState.Active,
      Messages =
      [
        new AssistantMessageModel(
          Guid.NewGuid(),
          false,
          "A Eucaristia é fonte e cume de toda a vida cristã (cf. CIC, n. 1324; Jo 6,51).",
          [
            new AssistantCitationModel(cicId, "CIC", "CIC, n. 1324", "A Eucaristia é fonte e cume de toda a vida cristã.", 0.94),
            new AssistantCitationModel(bibleId, "Biblia", "Jo 6,51", "Eu sou o pão vivo que desceu do céu.", 0.91)
          ])
      ]
    };

    var cut = ctx.Render<AssistantScreen>(parameters => parameters
      .Add(p => p.Model, model));

    Assert.Empty(cut.FindAll("[data-citation-card]"));

    var cicPill = cut.Find("[data-citation-ref=\"CIC, n. 1324\"]");
    cicPill.Click();

    var card = cut.Find("[data-citation-card=\"CIC, n. 1324\"]");
    Assert.Contains("Catecismo da Igreja Católica", card.TextContent, StringComparison.Ordinal);
    Assert.Contains("fonte e cume de toda a vida cristã", card.TextContent, StringComparison.Ordinal);

    cicPill.Click();
    Assert.Empty(cut.FindAll("[data-citation-card=\"CIC, n. 1324\"]"));
  }

  [Fact]
  public void Modo_offline_exibe_aviso_claro_e_botao_de_nova_tentativa()
  {
    using var ctx = new BunitContext();
    var retried = false;
    var model = new AssistantScreenModel
    {
      AccessState = AssistantAccessState.Offline,
      IsOffline = true
    };

    var cut = ctx.Render<AssistantScreen>(parameters => parameters
      .Add(p => p.Model, model)
      .Add(p => p.OnRetryConnection, () => retried = true));

    var banner = cut.Find("[data-assistant-offline=\"true\"]");
    Assert.Contains("Modo offline", banner.TextContent, StringComparison.Ordinal);
    Assert.Contains("Liturgia Diária", banner.TextContent, StringComparison.Ordinal);

    cut.Find("[data-assistant-retry=\"true\"]").Click();
    Assert.True(retried);
  }

  [Fact]
  public void Gaveta_de_historico_permite_selecionar_e_excluir_sessao()
  {
    using var ctx = new BunitContext();
    var sessionId = Guid.NewGuid();
    Guid? selectedId = null;
    Guid? deletedId = null;

    var model = new AssistantScreenModel
    {
      AccessState = AssistantAccessState.Active,
      Sessions =
      [
        new AssistantSessionItemModel(sessionId, "Estudo sobre os Sacramentos", "Hoje", 4, IsSelected: true)
      ]
    };

    var cut = ctx.Render<AssistantScreen>(parameters => parameters
      .Add(p => p.Model, model)
      .Add(p => p.OnSelectSession, id => selectedId = id)
      .Add(p => p.OnDeleteSession, id => deletedId = id));

    cut.Find("[data-assistant-history-btn=\"true\"]").Click();
    Assert.NotNull(cut.Find("[data-assistant-drawer=\"true\"]"));

    cut.Find($"[data-delete-session-id=\"{sessionId}\"]").Click();
    Assert.Equal(sessionId, deletedId);

    cut.Find($"[data-session-id=\"{sessionId}\"]").Click();
    Assert.Equal(sessionId, selectedId);
  }

  [Theory]
  [InlineData(LiturgAppearance.Pergaminho, "liturg-aparencia-pergaminho")]
  [InlineData(LiturgAppearance.Vigilia, "liturg-aparencia-vigilia")]
  public void Assistente_adapta_se_aos_temas_pergaminho_e_vigilia(LiturgAppearance appearance, string expectedClass)
  {
    using var ctx = new BunitContext();
    var model = new AssistantScreenModel
    {
      AccessState = AssistantAccessState.Active
    };

    var cut = ctx.Render<LiturgTheme>(parameters => parameters
      .Add(p => p.Appearance, appearance)
      .Add(p => p.ReadingScaleFactor, 1.15m)
      .AddChildContent<AssistantScreen>(child => child.Add(p => p.Model, model)));

    var root = cut.Find(".liturg-theme-root");
    Assert.Contains(expectedClass, root.ClassList);
    Assert.NotNull(cut.Find("[data-assistant-chat=\"true\"]"));
  }

  /// <summary>
  /// Garante que o aviso discreto de transparência pastoral é exibido tanto no paywall quanto no chat ativo (ADR-0040).
  /// </summary>
  [Theory]
  [InlineData(AssistantAccessState.Paywall)]
  [InlineData(AssistantAccessState.Unauthenticated)]
  [InlineData(AssistantAccessState.Active)]
  public void Exibe_aviso_discreto_de_transparencia_pastoral_no_paywall_e_no_chat(AssistantAccessState accessState)
  {
    using var ctx = new BunitContext();
    var model = new AssistantScreenModel
    {
      AccessState = accessState
    };

    var cut = ctx.Render<AssistantScreen>(parameters => parameters.Add(p => p.Model, model));
    var disclaimer = cut.Find("[data-assistant-disclaimer=\"true\"]");

    Assert.Contains("não substitui direção espiritual", disclaimer.TextContent, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public void Estado_erro_exibe_mensagem_e_aciona_nova_tentativa()
  {
    using var ctx = new BunitContext();
    var retried = false;
    var model = new AssistantScreenModel
    {
      AccessState = AssistantAccessState.Error,
      ErrorMessage = "Não foi possível consultar o status da sua assinatura no momento."
    };

    var cut = ctx.Render<AssistantScreen>(parameters => parameters
      .Add(p => p.Model, model)
      .Add(p => p.OnRetryConnection, () => retried = true));

    var errorBanner = cut.Find("[data-assistant-error=\"true\"]");
    Assert.Contains("Não foi possível consultar o status da sua assinatura no momento.", errorBanner.TextContent, StringComparison.Ordinal);

    cut.Find("[data-assistant-retry=\"true\"]").Click();
    Assert.True(retried);
  }

  [Fact]
  public void Paywall_exibe_planos_mensal_e_anual_e_notifica_selecao()
  {
    using var ctx = new BunitContext();
    string? selectedPlan = null;

    var model = new AssistantScreenModel
    {
      AccessState = AssistantAccessState.Paywall,
      CanStartSubscription = true,
      SelectedPlanCode = "liturg_anual",
      AvailablePlans =
      [
        new SubscriptionPlanOptionModel("liturg_mensal", "LITURG Mensal", "month", "R$ 9,99", "/mês"),
        new SubscriptionPlanOptionModel("liturg_anual", "LITURG Anual", "year", "R$ 99,90", "/ano", IsHighlighted: true, SavingsLabel: "Economize 17%")
      ]
    };

    var cut = ctx.Render<AssistantScreen>(parameters => parameters
      .Add(p => p.Model, model)
      .Add(p => p.OnPlanSelected, code => selectedPlan = code));

    var annualOption = cut.Find("[data-plan-option=\"liturg_anual\"]");
    Assert.Equal("true", annualOption.GetAttribute("aria-checked"));
    Assert.Contains("Economize 17%", annualOption.TextContent, StringComparison.Ordinal);
    Assert.DoesNotContain("dias gratuitos", annualOption.TextContent, StringComparison.OrdinalIgnoreCase);

    cut.Find("[data-plan-option=\"liturg_mensal\"]").Click();
    Assert.Equal("liturg_mensal", selectedPlan);
  }

  [Fact]
  public void Paywall_exibe_estado_de_confirmacao_pos_checkout_e_botao_verificar_novamente()
  {
    using var ctx = new BunitContext();
    var retried = false;

    var verifyingModel = new AssistantScreenModel
    {
      AccessState = AssistantAccessState.Paywall,
      IsVerifyingCheckout = true,
      IsProcessingSubscription = true
    };

    var cut = ctx.Render<AssistantScreen>(parameters => parameters
      .Add(p => p.Model, verifyingModel));

    Assert.Contains("Confirmando sua assinatura...", cut.Find("[data-assistant-verifying-checkout=\"true\"]").TextContent, StringComparison.Ordinal);

    var retryModel = new AssistantScreenModel
    {
      AccessState = AssistantAccessState.Paywall,
      CanRetryCheckoutVerification = true
    };

    cut.Render(parameters => parameters
      .Add(p => p.Model, retryModel)
      .Add(p => p.OnRetryCheckoutVerification, () => retried = true));

    cut.Find("[data-assistant-retry-verification=\"true\"]").Click();
    Assert.True(retried);
  }

  [Fact]
  public void Chat_ativo_em_GracePeriod_exibe_banner_e_abre_portal_de_pagamento()
  {
    using var ctx = new BunitContext();
    var portalOpened = false;

    var model = new AssistantScreenModel
    {
      AccessState = AssistantAccessState.Active,
      IsGracePeriod = true,
      CanManageSubscription = true
    };

    var cut = ctx.Render<AssistantScreen>(parameters => parameters
      .Add(p => p.Model, model)
      .Add(p => p.OnManageSubscription, () => portalOpened = true));

    var banner = cut.Find("[data-assistant-grace-banner=\"true\"]");
    Assert.Contains("atualize a forma de pagamento", banner.TextContent, StringComparison.OrdinalIgnoreCase);

    cut.Find("[data-assistant-manage-billing=\"true\"]").Click();
    Assert.True(portalOpened);
  }
}
