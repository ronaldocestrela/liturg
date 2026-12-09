namespace Liturg.Modules.Backoffice.Domain;

/// <summary>
/// Repositório dedicado aos refresh tokens administrativos em <c>backoffice.BackofficeRefreshTokens</c> (ADR-0042).
/// </summary>
public interface IBackofficeRefreshTokenRepository
{
  /// <summary>
  /// Persiste o hash de um novo refresh token administrativo.
  /// </summary>
  /// <param name="userId">Identificador do operador.</param>
  /// <param name="tokenHash">Hash SHA-256 em hexadecimal do refresh token.</param>
  /// <param name="expiresAtUtc">Instante UTC de expiração.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  Task StoreAsync(
    Guid userId,
    string tokenHash,
    DateTimeOffset expiresAtUtc,
    CancellationToken cancellationToken);

  /// <summary>
  /// Localiza o identificador do operador dono de um refresh token válido (não revogado e não expirado).
  /// </summary>
  /// <param name="tokenHash">Hash do refresh token.</param>
  /// <param name="nowUtc">Instante UTC de referência.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Identificador do operador ou <c>null</c> se inválido/expirado/revogado.</returns>
  Task<Guid?> FindUserIdByValidHashAsync(
    string tokenHash,
    DateTimeOffset nowUtc,
    CancellationToken cancellationToken);

  /// <summary>
  /// Revoga um refresh token administrativo específico pelo hash.
  /// </summary>
  /// <param name="tokenHash">Hash do refresh token.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><c>true</c> se um token ativo foi revogado.</returns>
  Task<bool> RevokeByHashAsync(string tokenHash, CancellationToken cancellationToken);

  /// <summary>
  /// Revoga todos os refresh tokens administrativos ativos de um operador.
  /// </summary>
  /// <param name="userId">Identificador do operador.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Quantidade de tokens revogados.</returns>
  Task<int> RevokeAllForUserAsync(Guid userId, CancellationToken cancellationToken);
}
