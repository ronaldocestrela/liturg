using Liturg.Modules.Account.Domain;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Resposta de autenticação com perfil mínimo.
/// </summary>
/// <param name="AccessToken">JWT de acesso.</param>
/// <param name="RefreshToken">Token de renovação.</param>
/// <param name="ExpiresInSeconds">Vida do access.</param>
/// <param name="Email">E-mail da conta.</param>
/// <param name="DisplayName">Nome de exibição.</param>
public sealed record SessionResponse(
  string AccessToken,
  string RefreshToken,
  int ExpiresInSeconds,
  string Email,
  string DisplayName);

/// <summary>
/// Mapeia par de tokens para resposta de sessão.
/// </summary>
public static class SessionResponseMapping
{
  /// <summary>
  /// Monta resposta pública.
  /// </summary>
  public static SessionResponse From(AccountUser user, TokenPair pair) =>
    new(pair.AccessToken, pair.RefreshToken, pair.ExpiresInSeconds, user.Email, user.DisplayName);
}