using Liturg.SharedKernel;

namespace Liturg.Modules.Account.Domain;

/// <summary>
/// Conta de usuário no LITURG com metadados operacionais e ciclo de vida (ADR-0017 e ADR-0043).
/// </summary>
/// <param name="Id">Identificador interno.</param>
/// <param name="Email">E-mail normalizado em minúsculas.</param>
/// <param name="DisplayName">Nome exibido na interface.</param>
/// <param name="PasswordHash">Hash da senha; nulo se a conta só usa provedor externo.</param>
/// <param name="CreatedAtUtc">Instante UTC de criação da conta.</param>
/// <param name="LastLoginAtUtc">Instante UTC do último login concluído.</param>
/// <param name="Status">Status operacional da conta (<see cref="AccountStatus"/>).</param>
/// <param name="SuspendedAtUtc">Instante UTC da suspensão quando <see cref="Status"/> é <see cref="AccountStatus.Suspended"/>.</param>
/// <param name="SuspensionReason">Motivo auditado da suspensão administrativa.</param>
/// <param name="Role">Papel atribuído à conta (<see cref="AccountRole"/>).</param>
public sealed record AccountUser(
  Guid Id,
  string Email,
  string DisplayName,
  string? PasswordHash,
  DateTimeOffset CreatedAtUtc = default,
  DateTimeOffset? LastLoginAtUtc = null,
  AccountStatus Status = AccountStatus.Active,
  DateTimeOffset? SuspendedAtUtc = null,
  string? SuspensionReason = null,
  AccountRole Role = AccountRole.User)
{
  /// <summary>
  /// Limite máximo de caracteres permitido para o motivo de suspensão administrativa.
  /// </summary>
  public const int MaxSuspensionReasonLength = 500;

  /// <summary>
  /// Indica se a conta encontra-se suspensa e impedida de autenticar ou consumir endpoints protegidos.
  /// </summary>
  public bool IsSuspended => Status == AccountStatus.Suspended;

  /// <summary>
  /// Suspende a conta de forma determinística exigindo motivo válido e auditável.
  /// </summary>
  /// <param name="reason">Motivo administrativo da suspensão.</param>
  /// <param name="suspendedAtUtc">Instante UTC em que a suspensão foi aplicada.</param>
  /// <returns><see cref="Result{T}"/> com a conta suspensa ou falha previsível de validação/conflito.</returns>
  public Result<AccountUser> Suspend(string? reason, DateTimeOffset suspendedAtUtc)
  {
    if (IsSuspended)
    {
      return Result.Failure<AccountUser>(AccountErrors.AccountAlreadySuspended);
    }

    if (string.IsNullOrWhiteSpace(reason))
    {
      return Result.Failure<AccountUser>(AccountErrors.SuspensionReasonRequired);
    }

    var trimmedReason = reason.Trim();
    if (trimmedReason.Length > MaxSuspensionReasonLength)
    {
      return Result.Failure<AccountUser>(AccountErrors.SuspensionReasonTooLong);
    }

    return Result.Success(
      this with
      {
        Status = AccountStatus.Suspended,
        SuspendedAtUtc = suspendedAtUtc,
        SuspensionReason = trimmedReason
      });
  }

  /// <summary>
  /// Reativa uma conta previamente suspensa, limpando o timestamp e o motivo de suspensão.
  /// </summary>
  /// <returns><see cref="Result{T}"/> com a conta reativada ou erro de conflito se já estiver ativa.</returns>
  public Result<AccountUser> Reactivate()
  {
    if (!IsSuspended)
    {
      return Result.Failure<AccountUser>(AccountErrors.AccountNotSuspended);
    }

    return Result.Success(
      this with
      {
        Status = AccountStatus.Active,
        SuspendedAtUtc = null,
        SuspensionReason = null
      });
  }

  /// <summary>
  /// Retorna uma cópia da conta com o instante UTC do último login atualizado.
  /// </summary>
  /// <param name="loginAtUtc">Instante UTC do login bem-sucedido.</param>
  /// <returns>Nova instância de <see cref="AccountUser"/> com <see cref="LastLoginAtUtc"/> atualizado.</returns>
  public AccountUser RecordLogin(DateTimeOffset loginAtUtc) =>
    this with { LastLoginAtUtc = loginAtUtc };

  /// <summary>
  /// Retorna uma cópia da conta com o papel atualizado.
  /// </summary>
  /// <param name="role">Novo papel operacional da conta.</param>
  /// <returns>Nova instância de <see cref="AccountUser"/> com <see cref="Role"/> atualizado.</returns>
  public AccountUser WithRole(AccountRole role) =>
    this with { Role = role };
}
