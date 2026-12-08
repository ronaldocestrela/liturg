using Liturg.Client.Shared.Layout;
using Liturg.UI.Razor.Models;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Testes de resolução de rota e visibilidade da navegação principal.
/// </summary>
public sealed class AppShellNavigationTests
{
  /// <summary>
  /// Rotas principais, incluindo /conta, mantêm a navegação principal visível.
  /// </summary>
  [Theory]
  [InlineData("")]
  [InlineData("liturgia")]
  [InlineData("tercos")]
  [InlineData("oracoes")]
  [InlineData("assistente")]
  [InlineData("conta")]
  public void ShowPrimaryNav_returns_true_for_top_level_routes(string relativePath)
  {
    Assert.True(AppShellNavigation.ShowPrimaryNav(relativePath));
  }

  /// <summary>
  /// Rotas de detalhe e internas ocultam a navegação principal.
  /// </summary>
  [Theory]
  [InlineData("tercos/SANTO_TERCO")]
  [InlineData("oracoes/pai_nosso")]
  [InlineData("preview")]
  [InlineData("not-found")]
  [InlineData("termos")]
  [InlineData("privacidade")]
  public void ShowPrimaryNav_returns_false_for_detail_and_internal_routes(string relativePath)
  {
    Assert.False(AppShellNavigation.ShowPrimaryNav(relativePath));
  }

  /// <summary>
  /// Resolve o destino correto na barra/trilho de navegação para cada rota.
  /// </summary>
  [Theory]
  [InlineData("", NavigationDestination.Liturgia)]
  [InlineData("liturgia", NavigationDestination.Liturgia)]
  [InlineData("tercos", NavigationDestination.Tercos)]
  [InlineData("oracoes", NavigationDestination.Oracoes)]
  [InlineData("assistente", NavigationDestination.Assistente)]
  [InlineData("/assistente/", NavigationDestination.Assistente)]
  [InlineData("conta", NavigationDestination.Conta)]
  [InlineData("/conta/", NavigationDestination.Conta)]
  public void ResolveDestination_maps_routes_correctly(string relativePath, NavigationDestination expected)
  {
    Assert.Equal(expected, AppShellNavigation.ResolveDestination(relativePath));
  }
}
