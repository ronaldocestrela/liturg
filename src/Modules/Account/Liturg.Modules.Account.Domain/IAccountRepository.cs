namespace Liturg.Modules.Account.Domain;

/// <summary>
/// Persistência de contas e documentos sincronizados.
/// </summary>
public interface IAccountRepository
{
  /// <summary>
  /// Busca usuário por e-mail.
  /// </summary>
  Task<AccountUser?> FindByEmailAsync(string email, CancellationToken cancellationToken);

  /// <summary>
  /// Busca usuário por id.
  /// </summary>
  Task<AccountUser?> FindByIdAsync(Guid userId, CancellationToken cancellationToken);

  /// <summary>
  /// Cria usuário com senha opcional.
  /// </summary>
  Task<AccountUser> CreateUserAsync(
    string email,
    string displayName,
    string? passwordHash,
    CancellationToken cancellationToken);

  /// <summary>
  /// Atualiza hash de senha, nome e metadados operacionais da conta.
  /// </summary>
  Task UpdateUserAsync(AccountUser user, CancellationToken cancellationToken);

  /// <summary>
  /// Atualiza o instante UTC do último login bem-sucedido do usuário (ADR-0043).
  /// </summary>
  Task UpdateLastLoginAsync(Guid userId, DateTimeOffset loginAtUtc, CancellationToken cancellationToken);

  /// <summary>
  /// Consulta exclusivamente o status operacional da conta para enforcement de bloqueio em requisições autenticadas (ADR-0043).
  /// </summary>
  Task<AccountStatus?> GetAccountStatusAsync(Guid userId, CancellationToken cancellationToken);

  /// <summary>
  /// Revoga globalmente todos os refresh tokens ativos de um usuário (ADR-0043).
  /// </summary>
  /// <returns>Quantidade de refresh tokens revogados.</returns>
  Task<int> RevokeAllRefreshTokensAsync(Guid userId, CancellationToken cancellationToken);

  /// <summary>
  /// Associa provedor externo ao usuário.
  /// </summary>
  Task LinkExternalAsync(
    Guid userId,
    ExternalProvider provider,
    string providerSubject,
    CancellationToken cancellationToken);

  /// <summary>
  /// Busca usuário pelo par provedor e subject.
  /// </summary>
  Task<AccountUser?> FindByExternalAsync(
    ExternalProvider provider,
    string providerSubject,
    CancellationToken cancellationToken);

  /// <summary>
  /// Persiste hash de refresh token.
  /// </summary>
  Task StoreRefreshTokenAsync(
    Guid userId,
    string tokenHash,
    DateTimeOffset expiresAt,
    CancellationToken cancellationToken);

  /// <summary>
  /// Revoga refresh pelo hash.
  /// </summary>
  Task<bool> RevokeRefreshTokenAsync(string tokenHash, CancellationToken cancellationToken);

  /// <summary>
  /// Obtém dono válido do refresh.
  /// </summary>
  Task<Guid?> FindUserIdByRefreshHashAsync(
    string tokenHash,
    DateTimeOffset now,
    CancellationToken cancellationToken);

  /// <summary>
  /// Favoritos do usuário.
  /// </summary>
  Task<FavoriteSnapshot> GetFavoritesAsync(Guid userId, CancellationToken cancellationToken);

  /// <summary>
  /// Grava favoritos com nova versão.
  /// </summary>
  Task<FavoriteSnapshot> SaveFavoritesAsync(
    Guid userId,
    long newVersion,
    IReadOnlyList<string> prayerIds,
    CancellationToken cancellationToken);

  /// <summary>
  /// Preferências do usuário.
  /// </summary>
  Task<PreferenceSnapshot> GetPreferencesAsync(Guid userId, CancellationToken cancellationToken);

  /// <summary>
  /// Grava preferências.
  /// </summary>
  Task<PreferenceSnapshot> SavePreferencesAsync(
    Guid userId,
    long newVersion,
    string appearance,
    decimal readingScale,
    CancellationToken cancellationToken);

  /// <summary>
  /// Progresso de um terço.
  /// </summary>
  Task<RosaryProgressSnapshot> GetRosaryProgressAsync(
    Guid userId,
    string rosaryKind,
    string mysterySet,
    CancellationToken cancellationToken);

  /// <summary>
  /// Grava progresso.
  /// </summary>
  Task<RosaryProgressSnapshot> SaveRosaryProgressAsync(
    Guid userId,
    long newVersion,
    string rosaryKind,
    string mysterySet,
    int stepIndex,
    bool isCompleted,
    CancellationToken cancellationToken);

  /// <summary>
  /// Log de conclusões.
  /// </summary>
  Task<RosaryCompletionLog> GetCompletionLogAsync(Guid userId, CancellationToken cancellationToken);

  /// <summary>
  /// Mescla conclusões e incrementa versão.
  /// </summary>
  Task<RosaryCompletionLog> SaveCompletionLogAsync(
    Guid userId,
    long newVersion,
    IReadOnlyList<RosaryCompletionEntry> entries,
    CancellationToken cancellationToken);

  /// <summary>
  /// Log append-only de atividades devocionais (leituras diárias e orações feitas).
  /// </summary>
  Task<DevotionalActivityLog> GetActivityLogAsync(Guid userId, CancellationToken cancellationToken);

  /// <summary>
  /// Grava o log de atividades devocionais com a nova versão.
  /// </summary>
  Task<DevotionalActivityLog> SaveActivityLogAsync(
    Guid userId,
    long newVersion,
    IReadOnlyList<DevotionalActivityEntry> entries,
    CancellationToken cancellationToken);
}