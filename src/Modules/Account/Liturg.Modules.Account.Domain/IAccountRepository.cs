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

  /// <summary>
  /// Consulta paginada e filtrada de contas para operações administrativas (ADR-0044).
  /// </summary>
  Task<AccountUserPageResult> QueryUsersAsync(
    AccountUserSearchFilter filter,
    CancellationToken cancellationToken);

  /// <summary>
  /// Carrega o resumo operacional da conta (provedores externos, sessões ativas e contagens devocionais) sem dados sensíveis.
  /// </summary>
  Task<AccountOperationalSummary?> GetOperationalSummaryAsync(
    Guid userId,
    DateTimeOffset nowUtc,
    CancellationToken cancellationToken);

  /// <summary>
  /// Conta quantas contas ativas possuem o papel <see cref="AccountRole.Admin"/>.
  /// </summary>
  Task<int> CountActiveAdminsAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Critérios de busca, filtragem e paginação de contas no repositório de Account.
/// </summary>
/// <param name="Search">Termo opcional para busca em e-mail ou nome de exibição.</param>
/// <param name="Status">Filtro opcional por status operacional.</param>
/// <param name="Role">Filtro opcional por papel atribuído.</param>
/// <param name="CreatedFromUtc">Data/hora UTC inicial do período de cadastro.</param>
/// <param name="CreatedToUtc">Data/hora UTC final do período de cadastro.</param>
/// <param name="IncludeUserIds">Restrição opcional de inclusão de identificadores (ex.: filtragem combinada por assinatura).</param>
/// <param name="ExcludeUserIds">Restrição opcional de exclusão de identificadores (ex.: usuários sem assinatura).</param>
/// <param name="Page">Número da página (base 1).</param>
/// <param name="PageSize">Quantidade de itens por página.</param>
public sealed record AccountUserSearchFilter(
  string? Search,
  AccountStatus? Status,
  AccountRole? Role,
  DateTimeOffset? CreatedFromUtc,
  DateTimeOffset? CreatedToUtc,
  IReadOnlyCollection<Guid>? IncludeUserIds,
  IReadOnlyCollection<Guid>? ExcludeUserIds,
  int Page,
  int PageSize);

/// <summary>
/// Página de contas retornada pelo repositório de Account.
/// </summary>
/// <param name="Items">Contas da página solicitada.</param>
/// <param name="TotalCount">Total de registros que atendem aos filtros.</param>
public sealed record AccountUserPageResult(
  IReadOnlyList<AccountUser> Items,
  int TotalCount);

/// <summary>
/// Resumo operacional de uma conta de usuário para visão 360° administrativa (ADR-0044).
/// </summary>
/// <param name="User">Dados cadastrais e ciclo de vida da conta.</param>
/// <param name="LinkedProviders">Provedores de login social vinculados à conta.</param>
/// <param name="ActiveRefreshTokenCount">Quantidade de refresh tokens ainda não expirados.</param>
/// <param name="FavoritesCount">Quantidade de orações favoritadas sincronizadas.</param>
/// <param name="RosaryCompletionsCount">Quantidade de terços concluídos registrados.</param>
/// <param name="DevotionalActivitiesCount">Quantidade de atividades devocionais registradas.</param>
public sealed record AccountOperationalSummary(
  AccountUser User,
  IReadOnlyList<ExternalProvider> LinkedProviders,
  int ActiveRefreshTokenCount,
  int FavoritesCount,
  int RosaryCompletionsCount,
  int DevotionalActivitiesCount);