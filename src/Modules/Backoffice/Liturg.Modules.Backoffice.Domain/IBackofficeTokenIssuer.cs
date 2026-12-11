namespace Liturg.Modules.Backoffice.Domain;

/// <summary>
/// Par de tokens administrativos emitido para sessão do Backoffice (ADR-0042).
/// </summary>
/// <param name="AccessToken">JWT com audiência <c>liturg-backoffice</c> e claim <c>role</c>.</param>
/// <param name="RefreshToken">Token opaco para rotação administrativa.</param>
/// <param name="ExpiresInSeconds">Tempo de vida do access token em segundos.</param>
/// <param name="RefreshLifetimeDays">Tempo de vida configurado do refresh token em dias.</param>
public sealed record BackofficeTokenPair(
  string AccessToken,
  string RefreshToken,
  int ExpiresInSeconds,
  int RefreshLifetimeDays);

/// <summary>
/// Emissor de tokens JWT e refresh tokens segregados do módulo Backoffice (ADR-0042).
/// </summary>
public interface IBackofficeTokenIssuer
{
  /// <summary>
  /// Emite um novo par de tokens para um operador administrativo autenticado.
  /// </summary>
  /// <param name="userId">Identificador do operador.</param>
  /// <param name="email">E-mail do operador.</param>
  /// <param name="displayName">Nome de exibição do operador.</param>
  /// <param name="role">Papel administrativo (<c>Analyst</c>, <c>Support</c> ou <c>Admin</c>).</param>
  /// <returns>Par de tokens emitido.</returns>
  BackofficeTokenPair IssueTokenPair(Guid userId, string email, string displayName, string role);

  /// <summary>
  /// Calcula o hash SHA-256 em hexadecimal do refresh token para armazenamento seguro.
  /// </summary>
  /// <param name="refreshToken">Refresh token opaco.</param>
  /// <returns>Representação hexadecimal do hash.</returns>
  string HashRefreshToken(string refreshToken);
}
