using Bunit;
using Liturg.Backoffice.Components.Pages;
using Liturg.Backoffice.Contracts;
using Liturg.Backoffice.Services;
using Liturg.SharedKernel;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Tests.Ui.Backoffice;

/// <summary>
/// Testes de interface (<c>bUnit</c>) da tela de login administrativo do Backoffice.
/// </summary>
public sealed class BackofficeLoginPageTests
{
  [Fact]
  public void Exibe_erro_de_ProblemDetails_quando_credenciais_sao_rejeitadas_e_nao_oferece_cadastro()
  {
    using var ctx = new BunitContext();
    var store = new FakeBackofficeSessionStore();
    var api = new FakeBackofficeApiClient
    {
      OnLogin = (_, _) => Result.Failure<BackofficeSessionModel>(
        new Error("Backoffice.Auth.Forbidden", "Conta sem permissão administrativa.", ErrorType.Forbidden))
    };

    ctx.Services.AddSingleton<IBackofficeSessionStore>(store);
    ctx.Services.AddSingleton<IBackofficeApiClient>(api);
    ctx.Services.AddSingleton(FakeBackofficeSessionStore.CreateRefresher(store));
    ctx.Services.AddSingleton<BackofficeSessionService>();

    var cut = ctx.Render<Login>();

    Assert.Contains("Não há cadastro público", cut.Markup, StringComparison.Ordinal);

    cut.Find("[data-bo-login-email=\"true\"]").Input("usuario@exemplo.com");
    cut.Find("[data-bo-login-password=\"true\"]").Input("Senha123!");
    cut.Find("[data-bo-login-form=\"true\"]").Submit();

    var banner = cut.Find("[data-bo-problem-banner=\"true\"]");
    Assert.Contains("Conta sem permissão administrativa.", banner.TextContent, StringComparison.Ordinal);
    Assert.Contains("Backoffice.Auth.Forbidden", banner.TextContent, StringComparison.Ordinal);
  }

  [Fact]
  public void Login_valido_salva_sessao_e_redireciona_para_dashboard_llm()
  {
    using var ctx = new BunitContext();
    var store = new FakeBackofficeSessionStore();
    var expectedOp = new BackofficeOperatorModel(Guid.NewGuid(), "admin@liturg.app", "Administrador", "Admin");
    var api = new FakeBackofficeApiClient
    {
      OnLogin = (_, _) => Result.Success(new BackofficeSessionModel("jwt-ok", "ref-ok", 900, expectedOp))
    };

    ctx.Services.AddSingleton<IBackofficeSessionStore>(store);
    ctx.Services.AddSingleton<IBackofficeApiClient>(api);
    ctx.Services.AddSingleton(FakeBackofficeSessionStore.CreateRefresher(store));
    ctx.Services.AddSingleton<BackofficeSessionService>();

    var cut = ctx.Render<Login>();
    cut.Find("[data-bo-login-email=\"true\"]").Input("admin@liturg.app");
    cut.Find("[data-bo-login-password=\"true\"]").Input("SenhaAdmin123!");
    cut.Find("[data-bo-login-form=\"true\"]").Submit();

    var nav = ctx.Services.GetRequiredService<NavigationManager>();
    Assert.True(store.IsAuthenticated);
    Assert.EndsWith("/llm", nav.Uri, StringComparison.Ordinal);
  }
}
