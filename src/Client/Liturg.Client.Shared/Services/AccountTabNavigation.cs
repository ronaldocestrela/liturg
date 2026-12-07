using Liturg.UI.Razor.Models;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Utilitários puros para resolução e serialização das abas da página <c>/conta</c>.
/// </summary>
public static class AccountTabNavigation
{
  /// <summary>
  /// Converte o valor do parâmetro de consulta <c>aba</c> em uma aba válida da página de Conta.
  /// </summary>
  /// <param name="query">Valor recebido da query string (pode ser nulo ou vazio).</param>
  /// <returns>Aba correspondente ou <see cref="AccountTabKind.Perfil"/> como padrão.</returns>
  public static AccountTabKind ParseQuery(string? query) =>
    query?.Trim().ToLowerInvariant() switch
    {
      "favoritos" => AccountTabKind.Favoritos,
      "conquistas" => AccountTabKind.Conquistas,
      "calendario" => AccountTabKind.Calendario,
      _ => AccountTabKind.Perfil
    };

  /// <summary>
  /// Extrai a aba selecionada diretamente da URI atual da página <c>/conta</c>.
  /// </summary>
  /// <param name="uri">URI completa ou relativa (ex.: <c>https://app/conta?aba=favoritos</c>).</param>
  /// <returns>Aba correspondente ao parâmetro <c>aba</c>, ou <see cref="AccountTabKind.Perfil"/> como padrão.</returns>
  public static AccountTabKind ParseFromUri(string? uri)
  {
    if (string.IsNullOrWhiteSpace(uri))
    {
      return AccountTabKind.Perfil;
    }

    var queryIndex = uri.IndexOf('?', StringComparison.Ordinal);
    if (queryIndex < 0 || queryIndex == uri.Length - 1)
    {
      return AccountTabKind.Perfil;
    }

    var queryPart = uri[(queryIndex + 1)..];
    var fragmentIndex = queryPart.IndexOf('#', StringComparison.Ordinal);
    if (fragmentIndex >= 0)
    {
      queryPart = queryPart[..fragmentIndex];
    }

    foreach (var segment in queryPart.Split('&', StringSplitOptions.RemoveEmptyEntries))
    {
      var eqIndex = segment.IndexOf('=', StringComparison.Ordinal);
      if (eqIndex <= 0)
      {
        continue;
      }

      var key = Uri.UnescapeDataString(segment[..eqIndex]);
      if (string.Equals(key, "aba", StringComparison.OrdinalIgnoreCase))
      {
        var value = Uri.UnescapeDataString(segment[(eqIndex + 1)..]);
        return ParseQuery(value);
      }
    }

    return AccountTabKind.Perfil;
  }

  /// <summary>
  /// Retorna o token estável de query string correspondente à aba informada.
  /// </summary>
  /// <param name="tab">Aba selecionada.</param>
  /// <returns>Identificador textual em minúsculas (<c>perfil</c>, <c>favoritos</c>, <c>conquistas</c> ou <c>calendario</c>).</returns>
  public static string ToQueryToken(AccountTabKind tab) => tab switch
  {
    AccountTabKind.Favoritos => "favoritos",
    AccountTabKind.Conquistas => "conquistas",
    AccountTabKind.Calendario => "calendario",
    _ => "perfil"
  };

  /// <summary>
  /// Constrói a rota relativa da página de Conta para a aba informada.
  /// </summary>
  /// <param name="tab">Aba de destino.</param>
  /// <returns><c>/conta</c> para a aba padrão ou <c>/conta?aba=...</c> para as demais abas.</returns>
  public static string ToRoute(AccountTabKind tab) => tab == AccountTabKind.Perfil
    ? "/conta"
    : $"/conta?aba={ToQueryToken(tab)}";
}
