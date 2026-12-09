using Liturg.SharedKernel;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Parâmetros de listagem paginada e filtrada de contas para o Backoffice (ADR-0041 e ADR-0044).
/// </summary>
/// <param name="Search">Termo opcional para busca em e-mail ou nome de exibição.</param>
/// <param name="Status">Filtro opcional por status (<c>Active</c> ou <c>Suspended</c>).</param>
/// <param name="Role">Filtro opcional por papel (<c>User</c>, <c>Analyst</c>, <c>Support</c> ou <c>Admin</c>).</param>
/// <param name="CreatedFromUtc">Data/hora UTC inicial do cadastro.</param>
/// <param name="CreatedToUtc">Data/hora UTC final do cadastro.</param>
/// <param name="IncludeUserIds">Restrição opcional de inclusão de identificadores de usuário.</param>
/// <param name="ExcludeUserIds">Restrição opcional de exclusão de identificadores de usuário.</param>
/// <param name="Page">Número da página (base 1).</param>
/// <param name="PageSize">Quantidade de registros por página (1 a 100).</param>
public sealed record AccountAdminListQuery(
  string? Search = null,
  string? Status = null,
  string? Role = null,
  DateTimeOffset? CreatedFromUtc = null,
  DateTimeOffset? CreatedToUtc = null,
  IReadOnlyCollection<Guid>? IncludeUserIds = null,
  IReadOnlyCollection<Guid>? ExcludeUserIds = null,
  int Page = 1,
  int PageSize = 20);

/// <summary>
/// Projeção resumida de uma conta para listagens administrativas.
/// </summary>
/// <param name="UserId">Identificador único da conta.</param>
/// <param name="Email">E-mail normalizado.</param>
/// <param name="DisplayName">Nome de exibição.</param>
/// <param name="Status">Status operacional (<c>Active</c> ou <c>Suspended</c>).</param>
/// <param name="Role">Papel atribuído (<c>User</c>, <c>Analyst</c>, <c>Support</c> ou <c>Admin</c>).</param>
/// <param name="CreatedAtUtc">Instante UTC de criação.</param>
/// <param name="LastLoginAtUtc">Instante UTC do último login concluído.</param>
/// <param name="SuspendedAtUtc">Instante UTC da suspensão, quando aplicável.</param>
/// <param name="SuspensionReason">Motivo da suspensão, quando aplicável.</param>
public sealed record AccountAdminUserListItem(
  Guid UserId,
  string Email,
  string DisplayName,
  string Status,
  string Role,
  DateTimeOffset CreatedAtUtc,
  DateTimeOffset? LastLoginAtUtc,
  DateTimeOffset? SuspendedAtUtc,
  string? SuspensionReason);

/// <summary>
/// Resultado paginado da listagem administrativa de contas.
/// </summary>
/// <param name="Items">Contas da página atual.</param>
/// <param name="Page">Página retornada (base 1).</param>
/// <param name="PageSize">Tamanho de página aplicado.</param>
/// <param name="TotalCount">Total geral de contas que atendem aos filtros.</param>
public sealed record AccountAdminUserPage(
  IReadOnlyList<AccountAdminUserListItem> Items,
  int Page,
  int PageSize,
  int TotalCount);

/// <summary>
/// Detalhe operacional de uma conta de usuário para visão 360° administrativa (sem credenciais ou conteúdo privado).
/// </summary>
/// <param name="UserId">Identificador único da conta.</param>
/// <param name="Email">E-mail normalizado.</param>
/// <param name="DisplayName">Nome de exibição.</param>
/// <param name="HasPassword">Indica se a conta possui senha local configurada.</param>
/// <param name="Status">Status operacional (<c>Active</c> ou <c>Suspended</c>).</param>
/// <param name="Role">Papel atribuído.</param>
/// <param name="CreatedAtUtc">Instante UTC de criação.</param>
/// <param name="LastLoginAtUtc">Instante UTC do último login.</param>
/// <param name="SuspendedAtUtc">Instante UTC da suspensão, quando suspensa.</param>
/// <param name="SuspensionReason">Motivo da suspensão, quando suspensa.</param>
/// <param name="LinkedProviders">Nomes dos provedores sociais vinculados (ex.: <c>Google</c>, <c>Apple</c>).</param>
/// <param name="ActiveRefreshTokenCount">Quantidade de sessões (refresh tokens) ativas no app.</param>
/// <param name="FavoritesCount">Quantidade de orações favoritadas.</param>
/// <param name="RosaryCompletionsCount">Quantidade de terços concluídos.</param>
/// <param name="DevotionalActivitiesCount">Quantidade de atividades devocionais registradas.</param>
public sealed record AccountAdminUserDetail(
  Guid UserId,
  string Email,
  string DisplayName,
  bool HasPassword,
  string Status,
  string Role,
  DateTimeOffset CreatedAtUtc,
  DateTimeOffset? LastLoginAtUtc,
  DateTimeOffset? SuspendedAtUtc,
  string? SuspensionReason,
  IReadOnlyList<string> LinkedProviders,
  int ActiveRefreshTokenCount,
  int FavoritesCount,
  int RosaryCompletionsCount,
  int DevotionalActivitiesCount);

/// <summary>
/// Resultado de mutação administrativa de ciclo de vida de conta (suspensão ou reativação).
/// </summary>
/// <param name="UserId">Identificador da conta afetada.</param>
/// <param name="Email">E-mail da conta afetada.</param>
/// <param name="Status">Novo status operacional.</param>
/// <param name="SuspendedAtUtc">Instante UTC da suspensão, se suspensa.</param>
/// <param name="SuspensionReason">Motivo da suspensão, se suspensa.</param>
/// <param name="RevokedClientRefreshTokens">Quantidade de refresh tokens do app revogados na operação.</param>
public sealed record AccountAdminLifecycleResult(
  Guid UserId,
  string Email,
  string Status,
  DateTimeOffset? SuspendedAtUtc,
  string? SuspensionReason,
  int RevokedClientRefreshTokens);

/// <summary>
/// Resultado da alteração administrativa de papel de uma conta.
/// </summary>
/// <param name="UserId">Identificador da conta afetada.</param>
/// <param name="Email">E-mail da conta afetada.</param>
/// <param name="PreviousRole">Papel anterior.</param>
/// <param name="NewRole">Novo papel aplicado.</param>
public sealed record AccountAdminRoleChangeResult(
  Guid UserId,
  string Email,
  string PreviousRole,
  string NewRole);

/// <summary>
/// Contrato público da camada Application do módulo Account para gestão administrativa de usuários pelo Backoffice (ADR-0041 e ADR-0044).
/// </summary>
public interface IAccountAdminService
{
  /// <summary>
  /// Lista contas de usuários de forma paginada e filtrada.
  /// </summary>
  Task<Result<AccountAdminUserPage>> ListUsersAsync(
    AccountAdminListQuery query,
    CancellationToken cancellationToken);

  /// <summary>
  /// Obtém os metadados operacionais de uma conta específica.
  /// </summary>
  Task<Result<AccountAdminUserDetail>> GetUserDetailAsync(
    Guid userId,
    CancellationToken cancellationToken);

  /// <summary>
  /// Suspende uma conta ativa, exigindo motivo válido e revogando imediatamente seus refresh tokens do app.
  /// </summary>
  Task<Result<AccountAdminLifecycleResult>> SuspendUserAsync(
    Guid userId,
    string reason,
    CancellationToken cancellationToken);

  /// <summary>
  /// Reativa uma conta previamente suspensa.
  /// </summary>
  Task<Result<AccountAdminLifecycleResult>> ReactivateUserAsync(
    Guid userId,
    CancellationToken cancellationToken);

  /// <summary>
  /// Revoga todos os refresh tokens ativos de uma conta no aplicativo público.
  /// </summary>
  Task<Result<int>> RevokeUserSessionsAsync(
    Guid userId,
    CancellationToken cancellationToken);

  /// <summary>
  /// Altera o papel operacional de uma conta, protegendo contra rebaixamento do último administrador ativo.
  /// </summary>
  Task<Result<AccountAdminRoleChangeResult>> ChangeUserRoleAsync(
    Guid userId,
    string newRole,
    CancellationToken cancellationToken);
}
