using Liturg.SharedKernel;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Identidade operacional de um usuário exposta pelo módulo Account ao Backoffice via contrato de Application (ADR-0041).
/// </summary>
/// <param name="UserId">Identificador único da conta.</param>
/// <param name="Email">E-mail normalizado em minúsculas.</param>
/// <param name="DisplayName">Nome de exibição da conta.</param>
/// <param name="Role">Papel operacional (<c>User</c>, <c>Analyst</c>, <c>Support</c> ou <c>Admin</c>).</param>
/// <param name="IsSuspended">Indica se a conta encontra-se suspensa administrativamente.</param>
public sealed record BackofficeOperatorIdentity(
  Guid UserId,
  string Email,
  string DisplayName,
  string Role,
  bool IsSuspended)
{
  /// <summary>
  /// Indica se o papel atual concede acesso administrativo ao Backoffice.
  /// </summary>
  public bool IsAdministrativeRole =>
    string.Equals(Role, "Analyst", StringComparison.Ordinal)
    || string.Equals(Role, "Support", StringComparison.Ordinal)
    || string.Equals(Role, "Admin", StringComparison.Ordinal);
}

/// <summary>
/// Desfecho do bootstrap idempotente do primeiro administrador do Backoffice (ADR-0042).
/// </summary>
public enum BootstrapAdminOutcome
{
  /// <summary>
  /// Nenhuma ação executada porque a configuração de bootstrap não foi fornecida.
  /// </summary>
  Skipped = 0,

  /// <summary>
  /// Nova conta criada já com papel <c>Admin</c>.
  /// </summary>
  Created = 1,

  /// <summary>
  /// Conta existente promovida para o papel <c>Admin</c> sem alteração de senha.
  /// </summary>
  Promoted = 2,

  /// <summary>
  /// Conta existente já possuía papel <c>Admin</c>.
  /// </summary>
  AlreadyAdmin = 3
}

/// <summary>
/// Resultado do processo de bootstrap do primeiro administrador do Backoffice.
/// </summary>
/// <param name="Outcome">Desfecho da operação idempotente.</param>
/// <param name="Operator">Identidade do administrador resultante quando não ignorado.</param>
public sealed record BootstrapAdminResult(
  BootstrapAdminOutcome Outcome,
  BackofficeOperatorIdentity? Operator);

/// <summary>
/// Contrato público da camada Application do módulo Account para autenticação administrativa e bootstrap do Backoffice (ADR-0041 e ADR-0042).
/// </summary>
public interface IBackofficeIdentityService
{
  /// <summary>
  /// Valida credenciais de e-mail e senha garantindo que a conta esteja ativa e possua papel administrativo.
  /// </summary>
  /// <param name="email">E-mail do operador.</param>
  /// <param name="password">Senha em texto plano para verificação contra o hash armazenado.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com a identidade do operador ou erro previsível de autenticação/autorização.</returns>
  Task<Result<BackofficeOperatorIdentity>> VerifyAdminCredentialsAsync(
    string email,
    string password,
    CancellationToken cancellationToken);

  /// <summary>
  /// Consulta o estado atual (status e papel) de uma conta pelo identificador para revalidação de sessão administrativa.
  /// </summary>
  /// <param name="userId">Identificador único do operador.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com a identidade atualizada ou falha se a conta não existir.</returns>
  Task<Result<BackofficeOperatorIdentity>> FindOperatorByIdAsync(
    Guid userId,
    CancellationToken cancellationToken);

  /// <summary>
  /// Garante de forma idempotente a existência ou promoção do primeiro administrador a partir de configuração externa (sem credenciais hardcoded).
  /// </summary>
  /// <param name="email">E-mail do administrador a ser provisionado ou promovido.</param>
  /// <param name="password">Senha obrigatória apenas quando a conta ainda não existir.</param>
  /// <param name="displayName">Nome de exibição opcional ao criar nova conta.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> indicando o desfecho da operação de bootstrap.</returns>
  Task<Result<BootstrapAdminResult>> EnsureBootstrapAdminAsync(
    string? email,
    string? password,
    string? displayName,
    CancellationToken cancellationToken);
}
