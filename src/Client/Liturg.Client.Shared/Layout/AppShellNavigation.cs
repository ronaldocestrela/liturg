using Liturg.UI.Razor.Models;

namespace Liturg.Client.Shared.Layout;

/// <summary>
/// Regras de exibição da navegação principal, espelhando o shell do protótipo Compose.
/// </summary>
public static class AppShellNavigation
{
  /// <summary>
  /// Indica se a barra ou trilho principal deve aparecer na rota atual.
  /// </summary>
  public static bool ShowPrimaryNav(string? relativePath)
  {
    if (string.IsNullOrWhiteSpace(relativePath))
    {
      return true;
    }

    var path = relativePath.Trim('/').ToLowerInvariant();
    if (path is "preview" or "not-found" or "error" or "termos" or "privacidade")
    {
      return false;
    }

    var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
    if (segments.Length >= 2 && segments[0] is "tercos" or "oracoes")
    {
      return false;
    }

    return true;
  }

  /// <summary>
  /// Resolve o destino selecionado a partir do caminho relativo.
  /// </summary>
  public static NavigationDestination ResolveDestination(string? relativePath)
  {
    var path = (relativePath ?? string.Empty).Trim('/').ToLowerInvariant();
    if (path.StartsWith("tercos", StringComparison.Ordinal))
    {
      return NavigationDestination.Tercos;
    }

    if (path.StartsWith("oracoes", StringComparison.Ordinal))
    {
      return NavigationDestination.Oracoes;
    }

    if (path.StartsWith("assistente", StringComparison.Ordinal))
    {
      return NavigationDestination.Assistente;
    }

    if (path.StartsWith("conta", StringComparison.Ordinal))
    {
      return NavigationDestination.Conta;
    }

    return NavigationDestination.Liturgia;
  }
}