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
  /// Exibe painel de conflito de sincronização quando há conflito pendente na conta autenticada.
  /// </summary>
  [Fact]
  public void Exibe_conflito_de_sincronizacao_quando_presente()
  {
    using var ctx = new BunitContext();
    var model = new AccountScreenModel(
      IsAuthenticated: true,
      DisplayName: "Devota",
      Email: "devota@liturg.test",
      HasSyncConflict: true,
      ConflictDocumentTitle: "Favoritos",
      ConflictDeviceSummary: "2 orações neste aparelho",
      ConflictAccountSummary: "4 orações na conta");

    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, model));

    Assert.Contains("Favoritos", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("Manter aparelho", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("Manter conta", cut.Markup, StringComparison.Ordinal);
  }

  /// <summary>
  /// Quando não autenticado, exibe opções de login social para Google, Microsoft e Apple em ambos os modos.
  /// </summary>
  [Fact]
  public void Exibe_opcoes_de_login_social_google_microsoft_e_apple_quando_nao_autenticado()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<AccountScreen>(parameters => parameters
      .Add(p => p.Model, new AccountScreenModel(IsAuthenticated: false)));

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
      .Add(p => p.Model, new AccountScreenModel(IsAuthenticated: true, DisplayName: "Devoto", Email: "d@liturg.test")));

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
      .Add(p => p.Model, new AccountScreenModel(IsAuthenticated: false))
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
      BusySocialProvider: "google");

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
}
