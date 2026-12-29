using AngleSharp.Dom;
using Bunit;
using Liturg.UI.Razor.Models;
using Liturg.UI.Razor.Screens;
using Xunit;

namespace Liturg.Tests.Ui;

/// <summary>
/// Testes de interface da tela dedicada de Conta.
/// </summary>
public sealed class AccountScreenTests
{
  /// <summary>
  /// Quando o usuário não está logado, exibe opções de login e oculta dados de perfil.
  /// </summary>
  [Fact]
  public void Exibe_opcoes_de_login_quando_nao_autenticado()
  {
    using var ctx = new BunitContext();
    var model = new AccountScreenModel(IsAuthenticated: false);

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, model));

    Assert.Contains("Entrar", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("Criar conta", cut.Markup, StringComparison.Ordinal);
    Assert.NotNull(cut.Find("input[type=\"email\"]"));
    Assert.NotNull(cut.Find("input[type=\"password\"]"));
    Assert.Empty(cut.FindAll("[data-account-action=\"sign-out\"]"));
    Assert.Empty(cut.FindAll("[data-account-tab]"));
  }

  /// <summary>
  /// Permite alternar para o modo de cadastro e dispara OnRegister com os dados preenchidos.
  /// </summary>
  [Fact]
  public void Alterna_para_criar_conta_e_dispara_on_register()
  {
    using var ctx = new BunitContext();
    (string Email, string Password, string DisplayName)? received = null;

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, new AccountScreenModel(IsAuthenticated: false))
      .Add(p => p.OnRegister, args => received = args));

    cut.Find("[data-account-mode=\"register\"]").Click();
    cut.Find("input[autocomplete=\"name\"]").Change("Maria Clara");
    cut.Find("input[type=\"email\"]").Change("maria@liturg.test");
    cut.Find("input[type=\"password\"]").Change("Segredo123!");
    cut.Find("[data-account-action=\"submit-register\"]").Click();

    Assert.NotNull(received);
    Assert.Equal("maria@liturg.test", received.Value.Email);
    Assert.Equal("Segredo123!", received.Value.Password);
    Assert.Equal("Maria Clara", received.Value.DisplayName);
  }

  /// <summary>
  /// Dispara OnSignIn no modo Entrar com e-mail e senha informados.
  /// </summary>
  [Fact]
  public void Dispara_on_sign_in_no_modo_entrar()
  {
    using var ctx = new BunitContext();
    (string Email, string Password)? received = null;

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, new AccountScreenModel(IsAuthenticated: false))
      .Add(p => p.OnSignIn, args => received = args));

    cut.Find("input[type=\"email\"]").Change("devoto@liturg.test");
    cut.Find("input[type=\"password\"]").Change("SenhaSegura1!");
    cut.Find("[data-account-action=\"submit-signin\"]").Click();

    Assert.NotNull(received);
    Assert.Equal("devoto@liturg.test", received.Value.Email);
    Assert.Equal("SenhaSegura1!", received.Value.Password);
  }

  /// <summary>
  /// Exibe mensagem de erro e desabilita submissão enquanto estiver ocupado.
  /// </summary>
  [Fact]
  public void Exibe_erro_e_bloqueia_botao_quando_ocupado()
  {
    using var ctx = new BunitContext();
    var model = new AccountScreenModel(
      IsAuthenticated: false,
      IsBusy: true,
      ErrorMessage: "Sem conexão com o servidor.");

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, model));

    Assert.Contains("Sem conexão com o servidor.", cut.Markup, StringComparison.Ordinal);
    var submit = cut.Find("[data-account-action=\"submit-signin\"]");
    Assert.True(submit.HasAttribute("disabled"));
  }

  /// <summary>
  /// Quando o usuário está logado, exibe nome, e-mail, resumo de sincronização e botão Sair.
  /// </summary>
  [Fact]
  public void Exibe_informacoes_do_usuario_quando_autenticado()
  {
    using var ctx = new BunitContext();
    var signedOut = false;
    var model = new AccountScreenModel(
      IsAuthenticated: true,
      DisplayName: "Devota",
      Email: "devota@liturg.test",
      FavoritesCount: 3);

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, model)
      .Add(p => p.OnSignOut, () => signedOut = true));

    Assert.Contains("Devota", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("devota@liturg.test", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("3", cut.Markup, StringComparison.Ordinal);
    Assert.Empty(cut.FindAll("input[type=\"password\"]"));

    cut.Find("[data-account-action=\"sign-out\"]").Click();
    Assert.True(signedOut);
  }

  /// <summary>
  /// Quando autenticado, não exibe painel manual de conflito de sincronização.
  /// </summary>
  [Fact]
  public void Nao_exibe_painel_de_conflito_de_sincronizacao_quando_autenticado()
  {
    using var ctx = new BunitContext();
    var model = new AccountScreenModel(
      IsAuthenticated: true,
      DisplayName: "Devota",
      Email: "devota@liturg.test",
      FavoritesCount: 4);

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, model));

    Assert.Empty(cut.FindAll(".sync-conflict-panel"));
    Assert.DoesNotContain("Manter aparelho", cut.Markup, StringComparison.Ordinal);
    Assert.DoesNotContain("Manter conta", cut.Markup, StringComparison.Ordinal);
  }

  /// <summary>
  /// Quando nenhum provedor social está habilitado, oculta os botões sociais e o divisor em ambos os modos.
  /// </summary>
  [Fact]
  public void Oculta_logins_sociais_e_divisor_quando_nenhum_provedor_habilitado()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, new AccountScreenModel(IsAuthenticated: false)));

    Assert.Empty(cut.FindAll("[data-account-social]"));
    Assert.Empty(cut.FindAll(".account-social-divider"));
    Assert.Empty(cut.FindAll(".account-social-list"));
    Assert.DoesNotContain("ou continue com", cut.Markup, StringComparison.Ordinal);

    cut.Find("[data-account-mode=\"register\"]").Click();
    Assert.Empty(cut.FindAll("[data-account-social]"));
    Assert.Empty(cut.FindAll(".account-social-divider"));
  }

  /// <summary>
  /// Quando apenas um subconjunto de provedores está habilitado, exibe somente os botões correspondentes.
  /// </summary>
  [Fact]
  public void Exibe_somente_provedores_sociais_habilitados()
  {
    using var ctx = new BunitContext();
    var model = new AccountScreenModel(
      IsAuthenticated: false,
      EnabledSocialProviders: ["google", "apple"]);

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, model));

    Assert.NotNull(cut.Find(".account-social-divider"));
    Assert.NotNull(cut.Find("[data-account-social=\"google\"]"));
    Assert.NotNull(cut.Find("[data-account-social=\"apple\"]"));
    Assert.Empty(cut.FindAll("[data-account-social=\"microsoft\"]"));
    Assert.Contains("Continuar com Google", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("Continuar com Apple", cut.Markup, StringComparison.Ordinal);
    Assert.DoesNotContain("Continuar com Microsoft", cut.Markup, StringComparison.Ordinal);
  }

  /// <summary>
  /// Quando não autenticado e todos os provedores estão habilitados, exibe Google, Microsoft e Apple em ambos os modos.
  /// </summary>
  [Fact]
  public void Exibe_opcoes_de_login_social_google_microsoft_e_apple_quando_nao_autenticado()
  {
    using var ctx = new BunitContext();
    var model = new AccountScreenModel(
      IsAuthenticated: false,
      EnabledSocialProviders: ["google", "microsoft", "apple"]);

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, model));

    Assert.NotNull(cut.Find("[data-account-social=\"google\"]"));
    Assert.NotNull(cut.Find("[data-account-social=\"microsoft\"]"));
    Assert.NotNull(cut.Find("[data-account-social=\"apple\"]"));
    Assert.Contains("Continuar com Google", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("Continuar com Microsoft", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("Continuar com Apple", cut.Markup, StringComparison.Ordinal);

    cut.Find("[data-account-mode=\"register\"]").Click();
    Assert.NotNull(cut.Find("[data-account-social=\"google\"]"));
    Assert.NotNull(cut.Find("[data-account-social=\"microsoft\"]"));
    Assert.NotNull(cut.Find("[data-account-social=\"apple\"]"));
  }

  /// <summary>
  /// Oculta botões de login social quando o usuário já está autenticado.
  /// </summary>
  [Fact]
  public void Oculta_opcoes_de_login_social_quando_autenticado()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, new AccountScreenModel(
        IsAuthenticated: true,
        DisplayName: "Devoto",
        Email: "d@liturg.test",
        EnabledSocialProviders: ["google", "microsoft", "apple"])));

    Assert.Empty(cut.FindAll("[data-account-social]"));
  }

  /// <summary>
  /// Dispara OnExternalSignIn com o identificador correto ao clicar em Google, Microsoft e Apple.
  /// </summary>
  [Theory]
  [InlineData("google")]
  [InlineData("microsoft")]
  [InlineData("apple")]
  public void Dispara_on_external_sign_in_para_cada_provedor(string provider)
  {
    using var ctx = new BunitContext();
    string? received = null;

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, new AccountScreenModel(
        IsAuthenticated: false,
        EnabledSocialProviders: ["google", "microsoft", "apple"]))
      .Add(p => p.OnExternalSignIn, p => received = p));

    cut.Find($"[data-account-social=\"{provider}\"]").Click();

    Assert.Equal(provider, received);
  }

  /// <summary>
  /// Bloqueia botões sociais e exibe status no provedor ativo durante autenticação.
  /// </summary>
  [Fact]
  public void Bloqueia_botoes_sociais_quando_ocupado()
  {
    using var ctx = new BunitContext();
    var model = new AccountScreenModel(
      IsAuthenticated: false,
      IsBusy: true,
      BusySocialProvider: "google",
      EnabledSocialProviders: ["google", "microsoft", "apple"]);

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, model));

    var googleBtn = cut.Find("[data-account-social=\"google\"]");
    var msBtn = cut.Find("[data-account-social=\"microsoft\"]");
    var appleBtn = cut.Find("[data-account-social=\"apple\"]");

    Assert.True(googleBtn.HasAttribute("disabled"));
    Assert.True(msBtn.HasAttribute("disabled"));
    Assert.True(appleBtn.HasAttribute("disabled"));
    Assert.Contains("Conectando com Google…", googleBtn.TextContent, StringComparison.Ordinal);
  }

  /// <summary>
  /// Quando o usuário não está autenticado, oculta as abas da conta e exibe somente as opções de login,
  /// independentemente da aba selecionada no modelo.
  /// </summary>
  [Theory]
  [InlineData(AccountTabKind.Perfil)]
  [InlineData(AccountTabKind.Favoritos)]
  [InlineData(AccountTabKind.Conquistas)]
  [InlineData(AccountTabKind.Calendario)]
  public void Oculta_abas_e_exibe_somente_login_quando_nao_autenticado(AccountTabKind selectedTab)
  {
    using var ctx = new BunitContext();
    var model = new AccountScreenModel(
      IsAuthenticated: false,
      SelectedTab: selectedTab,
      FavoritesCount: 1,
      Favorites: [new AccountFavoriteItemModel("ave-maria", "MARIANAS", "Ave Maria", "Ave Maria")],
      CompletedRosariesCount: 1,
      EnabledSocialProviders: ["google"]);

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, model));

    Assert.Empty(cut.FindAll("[data-account-tab]"));
    Assert.Empty(cut.FindAll("#account-panel-favoritos"));
    Assert.Empty(cut.FindAll("#account-panel-conquistas"));
    Assert.NotNull(cut.Find("[data-account-mode=\"signin\"]"));
    Assert.NotNull(cut.Find("[data-account-mode=\"register\"]"));
    Assert.NotNull(cut.Find("[data-account-social=\"google\"]"));
    Assert.NotNull(cut.Find("input[type=\"email\"]"));
    Assert.NotNull(cut.Find("input[type=\"password\"]"));
  }

  /// <summary>
  /// Quando autenticado, exibe as três abas de navegação (Informações, Favoritos e Conquistas) e dispara OnTabSelected ao clicar.
  /// </summary>
  [Fact]
  public void Exibe_navegacao_de_abas_e_dispara_on_tab_selected_quando_autenticado()
  {
    using var ctx = new BunitContext();
    AccountTabKind? selected = null;
    var model = new AccountScreenModel(
      IsAuthenticated: true,
      DisplayName: "Devota",
      Email: "devota@liturg.test",
      SelectedTab: AccountTabKind.Perfil);

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, model)
      .Add(p => p.OnTabSelected, tab => selected = tab));

    var perfilTab = cut.Find("[data-account-tab=\"perfil\"]");
    var favoritosTab = cut.Find("[data-account-tab=\"favoritos\"]");
    var conquistasTab = cut.Find("[data-account-tab=\"conquistas\"]");

    Assert.Equal("true", perfilTab.GetAttribute("aria-selected"));
    Assert.Equal("false", favoritosTab.GetAttribute("aria-selected"));
    Assert.Equal("false", conquistasTab.GetAttribute("aria-selected"));

    favoritosTab.Click();
    Assert.Equal(AccountTabKind.Favoritos, selected);

    conquistasTab.Click();
    Assert.Equal(AccountTabKind.Conquistas, selected);

    var calendarioTab = cut.Find("[data-account-tab=\"calendario\"]");
    Assert.Equal("false", calendarioTab.GetAttribute("aria-selected"));
    calendarioTab.Click();
    Assert.Equal(AccountTabKind.Calendario, selected);
  }

  /// <summary>
  /// Na aba Favoritos com lista preenchida, exibe as orações e aciona callbacks de abrir e remover.
  /// </summary>
  [Fact]
  public void Aba_favoritos_exibe_oracoes_e_aciona_abrir_e_remover()
  {
    using var ctx = new BunitContext();
    string? openedId = null;
    string? removedId = null;
    var model = new AccountScreenModel(
      IsAuthenticated: true,
      DisplayName: "Devota",
      Email: "devota@liturg.test",
      FavoritesCount: 1,
      SelectedTab: AccountTabKind.Favoritos,
      Favorites:
      [
        new AccountFavoriteItemModel("ave-maria", "MARIANAS", "Ave Maria", "Ave Maria")
      ]);

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, model)
      .Add(p => p.OnOpenPrayer, id => openedId = id)
      .Add(p => p.OnRemoveFavorite, id => removedId = id));

    Assert.Contains("Ave Maria", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("MARIANAS", cut.Markup, StringComparison.Ordinal);

    cut.Find("[data-favorite-open=\"ave-maria\"]").Click();
    Assert.Equal("ave-maria", openedId);

    cut.Find("[data-favorite-remove=\"ave-maria\"]").Click();
    Assert.Equal("ave-maria", removedId);
  }

  /// <summary>
  /// Na aba Favoritos sem itens salvos, exibe estado vazio e aciona navegação para orações.
  /// </summary>
  [Fact]
  public void Aba_favoritos_vazia_exibe_estado_vazio_e_botao_explorar()
  {
    using var ctx = new BunitContext();
    var explored = false;
    var model = new AccountScreenModel(
      IsAuthenticated: true,
      DisplayName: "Devota",
      Email: "devota@liturg.test",
      SelectedTab: AccountTabKind.Favoritos,
      Favorites: []);

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, model)
      .Add(p => p.OnExplorePrayers, () => explored = true));

    Assert.Contains("Nenhuma oração favorita ainda", cut.Markup, StringComparison.Ordinal);
    cut.Find("[data-account-action=\"explore-prayers\"]").Click();
    Assert.True(explored);
  }

  /// <summary>
  /// Na aba Conquistas, exibe resumo de marcos alcançados e cards de progresso.
  /// </summary>
  [Fact]
  public void Aba_conquistas_exibe_marcos_alcancados_e_em_progresso()
  {
    using var ctx = new BunitContext();
    var model = new AccountScreenModel(
      IsAuthenticated: true,
      DisplayName: "Devota",
      Email: "devota@liturg.test",
      SelectedTab: AccountTabKind.Conquistas,
      CompletedRosariesCount: 2,
      Achievements:
      [
        new AccountAchievementModel(
          "primeiro-terco",
          "Primeiro Terço",
          "Conclua seu primeiro terço guiado completo no LITURG.",
          1,
          1,
          true,
          "Alcançada",
          "Alcançada em 7 de dezembro de 2026"),
        new AccountAchievementModel(
          "constancia-terco",
          "Constância no Terço",
          "Conclua 7 terços completos ao longo da sua caminhada.",
          2,
          7,
          false,
          "2 de 7")
      ]);

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, model));

    Assert.Contains("1 de 2", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("Primeiro Terço", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("Alcançada", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("Alcançada em 7 de dezembro de 2026", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("Constância no Terço", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("2 de 7", cut.Markup, StringComparison.Ordinal);
    Assert.NotNull(cut.Find("[data-achievement-id=\"primeiro-terco\"][data-achievement-unlocked=\"true\"]"));
    Assert.NotNull(cut.Find("[data-achievement-date=\"primeiro-terco\"]"));
    Assert.NotNull(cut.Find("[data-achievement-id=\"constancia-terco\"][data-achievement-unlocked=\"false\"]"));
    Assert.Empty(cut.FindAll("[data-achievement-date=\"constancia-terco\"]"));
  }

  /// <summary>
  /// Renderiza a aba Calendário com grade mensal, indicadores de atividades, lista do dia e callbacks de navegação.
  /// </summary>
  [Fact]
  public void Aba_calendario_exibe_atividades_e_dispara_navegacao()
  {
    using var ctx = new BunitContext();
    var prevClicked = false;
    var nextClicked = false;
    DateOnly? selectedDay = null;

    var day7 = new DateOnly(2026, 12, 7);
    var day8 = new DateOnly(2026, 12, 8);
    var calendar = new AccountCalendarModel(
      Year: 2026,
      Month: 12,
      MonthTitle: "Dezembro de 2026",
      SelectedDate: day7,
      SelectedDateLabel: "7 de dezembro de 2026",
      IsCurrentMonthToday: true,
      ActiveDaysCount: 1,
      LiturgyCount: 1,
      RosaryCount: 1,
      PrayerCount: 1,
      Days:
      [
        new AccountCalendarDayModel(day7, 7, true, true, true, true, true, true, 4, HasBibleChallenge: true),
        new AccountCalendarDayModel(day8, 8, true, false, false, false, false, false, 0)
      ],
      SelectedDayActivities:
      [
        new AccountCalendarActivityItemModel(
          Guid.NewGuid(),
          AccountCalendarActivityKind.Terco,
          "Terço rezado",
          "Santo Terço • Mistérios Gozosos",
          "18:15"),
        new AccountCalendarActivityItemModel(
          Guid.NewGuid(),
          AccountCalendarActivityKind.LeituraDiaria,
          "Leitura diária",
          "Segunda-feira da 2ª Semana do Advento",
          "07:30"),
        new AccountCalendarActivityItemModel(
          Guid.NewGuid(),
          AccountCalendarActivityKind.Oracao,
          "Oração feita",
          "Pai Nosso",
          "12:05",
          "pai_nosso"),
        new AccountCalendarActivityItemModel(
          Guid.NewGuid(),
          AccountCalendarActivityKind.DesafioBiblia,
          "Desafio da Bíblia",
          "Desafio da Bíblia — Dia 12 (Gn 37–40)",
          "15:45",
          "biblia:cycle:dia-12")
      ],
      BibleChallengeCount: 1);

    var model = new AccountScreenModel(
      IsAuthenticated: true,
      DisplayName: "Devoto",
      Email: "devoto@liturg.test",
      SelectedTab: AccountTabKind.Calendario,
      Calendar: calendar);

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, model)
      .Add(p => p.OnCalendarPreviousMonth, () => prevClicked = true)
      .Add(p => p.OnCalendarNextMonth, () => nextClicked = true)
      .Add(p => p.OnCalendarDaySelected, d => selectedDay = d));

    Assert.NotNull(cut.Find("#account-panel-calendario"));
    Assert.Contains("Dezembro de 2026", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("Santo Terço • Mistérios Gozosos", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("Segunda-feira da 2ª Semana do Advento", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("Pai Nosso", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("Desafio da Bíblia — Dia 12 (Gn 37–40)", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("1 dia de Bíblia", cut.Find("[data-calendar-summary=\"bible\"]").TextContent, StringComparison.Ordinal);
    Assert.NotNull(cut.Find(".account-calendar-dot-bible"));
    Assert.NotNull(cut.Find(".account-calendar-activity-icon-bible"));

    cut.Find("[data-calendar-action=\"prev-month\"]").Click();
    cut.Find("[data-calendar-action=\"next-month\"]").Click();
    cut.Find("[data-calendar-day=\"2026-12-08\"]").Click();

    Assert.True(prevClicked);
    Assert.True(nextClicked);
    Assert.Equal(day8, selectedDay);
  }

  /// <summary>
  /// Quando o usuário autenticado não possui assinatura, exibe resumo de benefícios e botão Assinar plano LITURG.
  /// </summary>
  [Fact]
  public void Exibe_beneficios_e_cta_quando_sem_assinatura()
  {
    using var ctx = new BunitContext();
    var started = false;
    var model = new AccountScreenModel(
      IsAuthenticated: true,
      DisplayName: "Devoto",
      Email: "devoto@liturg.test",
      Subscription: new AccountSubscriptionModel(
        IsLoaded: true,
        HasActiveAccess: false,
        Status: null));

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, model)
      .Add(p => p.OnStartSubscription, () => started = true));

    Assert.Contains("Assistente Bíblico e Catequético", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("sem anúncios", cut.Markup, StringComparison.Ordinal);
    var cta = cut.Find("[data-subscription-action=\"start\"]");
    Assert.Contains("Assinar plano LITURG", cta.TextContent, StringComparison.Ordinal);
    cta.Click();
    Assert.True(started);
  }

  /// <summary>
  /// Quando a assinatura Stripe está ativa, exibe plano, provedor, próxima renovação e botão Gerenciar assinatura.
  /// </summary>
  [Fact]
  public void Exibe_detalhes_e_botao_portal_quando_assinatura_stripe_ativa()
  {
    using var ctx = new BunitContext();
    var managed = false;
    var renewal = new DateTimeOffset(2027, 1, 15, 15, 0, 0, TimeSpan.Zero);
    var model = new AccountScreenModel(
      IsAuthenticated: true,
      DisplayName: "Devota",
      Email: "devota@liturg.test",
      Subscription: new AccountSubscriptionModel(
        IsLoaded: true,
        HasActiveAccess: true,
        Status: "Active",
        Provider: "Stripe",
        PlanCode: "liturg_anual",
        CurrentPeriodEndUtc: renewal));

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, model)
      .Add(p => p.OnManageSubscription, () => managed = true));

    Assert.Contains("Plano Anual", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("Stripe", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("15/01/2027", cut.Markup, StringComparison.Ordinal);

    var portalBtn = cut.Find("[data-subscription-action=\"manage-portal\"]");
    Assert.Contains("Gerenciar assinatura", portalBtn.TextContent, StringComparison.Ordinal);
    portalBtn.Click();
    Assert.True(managed);
  }

  /// <summary>
  /// Quando a assinatura ativa é de cortesia (Manual), exibe Cortesia sem botão de portal Stripe.
  /// </summary>
  [Fact]
  public void Oculta_botao_portal_stripe_para_assinatura_manual_cortesia()
  {
    using var ctx = new BunitContext();
    var model = new AccountScreenModel(
      IsAuthenticated: true,
      DisplayName: "Devota",
      Email: "devota@liturg.test",
      Subscription: new AccountSubscriptionModel(
        IsLoaded: true,
        HasActiveAccess: true,
        Status: "Active",
        Provider: "Manual",
        PlanCode: "liturg_cortesia",
        CurrentPeriodEndUtc: new DateTimeOffset(2027, 6, 1, 12, 0, 0, TimeSpan.Zero)));

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, model));

    Assert.Contains("Cortesia", cut.Markup, StringComparison.Ordinal);
    Assert.Empty(cut.FindAll("[data-subscription-action=\"manage-portal\"]"));
  }

  /// <summary>
  /// Em período de carência (GracePeriod), exibe banner de falha na cobrança e botão prioritário Atualizar forma de pagamento.
  /// </summary>
  [Fact]
  public void Exibe_banner_de_carencia_e_botao_atualizar_pagamento()
  {
    using var ctx = new BunitContext();
    var managed = false;
    var model = new AccountScreenModel(
      IsAuthenticated: true,
      DisplayName: "Devoto",
      Email: "devoto@liturg.test",
      Subscription: new AccountSubscriptionModel(
        IsLoaded: true,
        HasActiveAccess: true,
        Status: "GracePeriod",
        Provider: "Stripe",
        PlanCode: "liturg_mensal",
        CurrentPeriodEndUtc: new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero)));

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, model)
      .Add(p => p.OnManageSubscription, () => managed = true));

    Assert.NotNull(cut.Find("[data-subscription-banner=\"grace-period\"]"));
    Assert.Contains("Falha na cobrança", cut.Markup, StringComparison.Ordinal);

    var updateBtn = cut.Find("[data-subscription-action=\"update-payment\"]");
    Assert.Contains("Atualizar forma de pagamento", updateBtn.TextContent, StringComparison.Ordinal);
    updateBtn.Click();
    Assert.True(managed);
  }

  /// <summary>
  /// Quando cancelada com acesso vigente, exibe data de acesso garantido e botão Reativar assinatura no Portal.
  /// </summary>
  [Fact]
  public void Exibe_acesso_garantido_e_reativacao_quando_cancelada_vigente()
  {
    using var ctx = new BunitContext();
    var managed = false;
    var endUtc = new DateTimeOffset(2026, 12, 31, 15, 0, 0, TimeSpan.Zero);
    var model = new AccountScreenModel(
      IsAuthenticated: true,
      DisplayName: "Devoto",
      Email: "devoto@liturg.test",
      Subscription: new AccountSubscriptionModel(
        IsLoaded: true,
        HasActiveAccess: true,
        Status: "Canceled",
        Provider: "Stripe",
        PlanCode: "liturg_mensal",
        CurrentPeriodEndUtc: endUtc));

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, model)
      .Add(p => p.OnManageSubscription, () => managed = true));

    Assert.Contains("Acesso garantido até 31/12/2026", cut.Markup, StringComparison.Ordinal);
    var reactivateBtn = cut.Find("[data-subscription-action=\"reactivate-portal\"]");
    Assert.Contains("Reativar assinatura", reactivateBtn.TextContent, StringComparison.Ordinal);
    reactivateBtn.Click();
    Assert.True(managed);
  }

  /// <summary>
  /// Quando expirada ou revogada, exibe status encerrado e CTA para assinar novamente.
  /// </summary>
  [Theory]
  [InlineData("Expired")]
  [InlineData("Revoked")]
  public void Exibe_status_encerrado_e_cta_quando_expirada_ou_revogada(string status)
  {
    using var ctx = new BunitContext();
    var started = false;
    var model = new AccountScreenModel(
      IsAuthenticated: true,
      DisplayName: "Devoto",
      Email: "devoto@liturg.test",
      Subscription: new AccountSubscriptionModel(
        IsLoaded: true,
        HasActiveAccess: false,
        Status: status,
        Provider: "Stripe",
        PlanCode: "liturg_mensal"));

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, model)
      .Add(p => p.OnStartSubscription, () => started = true));

    Assert.NotNull(cut.Find("[data-subscription-ended]"));
    var cta = cut.Find("[data-subscription-action=\"start\"]");
    Assert.Contains("Assinar novamente", cta.TextContent, StringComparison.Ordinal);
    cta.Click();
    Assert.True(started);
  }
}
