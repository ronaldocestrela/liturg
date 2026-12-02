namespace Liturg.Modules.Account.Domain;

/// <summary>
/// Emissão de tokens de sessão do LITURG.
/// </summary>
public interface ITokenIssuer
{
  /// <summary>
  /// Cria par acesso + refresh.
  /// </summary>
  TokenPair IssueTokenPair(AccountUser user);

  /// <summary>
  /// Gera refresh opaco.
  /// </summary>
  string CreateRefreshToken();

  /// <summary>
  /// Hash do refresh para armazenamento.
  /// </summary>
  string HashRefreshToken(string refreshToken);
}

/// <summary>
/// Par de tokens devolvido ao cliente.
/// </summary>
/// <param name="AccessToken">JWT de acesso.</param>
/// <param name="RefreshToken">Token opaco para renovação.</param>
/// <param name="ExpiresInSeconds">Vida do access em segundos.</param>
public sealed record TokenPair(string AccessToken, string RefreshToken, int ExpiresInSeconds);