using Liturg.Modules.Account.Application;
using Liturg.Modules.Assistant.Application.Chat;
using Liturg.Modules.Subscriptions.Application.Contracts;

namespace Liturg.Modules.Backoffice.Application.Users;

/// <summary>
/// Linha resumida de um usuário na listagem administrativa combinando dados de Account e Subscriptions (ADR-0041 e ADR-0044).
/// </summary>
/// <param name="UserId">Identificador único da conta.</param>
/// <param name="Email">E-mail normalizado.</param>
/// <param name="DisplayName">Nome de exibição.</param>
/// <param name="Status">Status operacional (<c>Active</c> ou <c>Suspended</c>).</param>
/// <param name="Role">Papel atribuído (<c>User</c>, <c>Analyst</c>, <c>Support</c> ou <c>Admin</c>).</param>
/// <param name="CreatedAtUtc">Instante UTC de criação.</param>
/// <param name="LastLoginAtUtc">Instante UTC do último login.</param>
/// <param name="SuspendedAtUtc">Instante UTC da suspensão, se suspensa.</param>
/// <param name="SuspensionReason">Motivo da suspensão, se suspensa.</param>
/// <param name="Subscription">Resumo da assinatura mais recente ou <c>null</c> se não assinante.</param>
public sealed record AdminUserSummaryItem(
  Guid UserId,
  string Email,
  string DisplayName,
  string Status,
  string Role,
  DateTimeOffset CreatedAtUtc,
  DateTimeOffset? LastLoginAtUtc,
  DateTimeOffset? SuspendedAtUtc,
  string? SuspensionReason,
  SubscriptionAdminSummary? Subscription);

/// <summary>
/// Resultado paginado da listagem administrativa de usuários.
/// </summary>
/// <param name="Items">Usuários da página atual.</param>
/// <param name="Page">Página retornada (base 1).</param>
/// <param name="PageSize">Tamanho de página aplicado.</param>
/// <param name="TotalCount">Total de usuários que atendem aos filtros.</param>
public sealed record AdminUserListPage(
  IReadOnlyList<AdminUserSummaryItem> Items,
  int Page,
  int PageSize,
  int TotalCount);

/// <summary>
/// Visão 360° administrativa de um usuário combinando conta, assinatura e consumo/cotas LLM (sem conteúdo de conversas, ADR-0044).
/// </summary>
/// <param name="Account">Metadados operacionais da conta e contagens devocionais.</param>
/// <param name="Subscription">Assinatura atual e webhooks recentes processados.</param>
/// <param name="Assistant">Contagem de sessões, consumo LLM do dia/mês e status de cotas.</param>
public sealed record AdminUser360Detail(
  AccountAdminUserDetail Account,
  SubscriptionAdminDetail Subscription,
  AssistantUserQuotaStatusDto Assistant);

/// <summary>
/// Resultado da revogação global de sessões (refresh tokens) de um usuário.
/// </summary>
/// <param name="UserId">Identificador do usuário alvo.</param>
/// <param name="RevokedClientRefreshTokens">Refresh tokens do aplicativo público revogados.</param>
/// <param name="RevokedBackofficeRefreshTokens">Refresh tokens administrativos do Backoffice revogados.</param>
public sealed record AdminUserSessionsRevokedResult(
  Guid UserId,
  int RevokedClientRefreshTokens,
  int RevokedBackofficeRefreshTokens);
