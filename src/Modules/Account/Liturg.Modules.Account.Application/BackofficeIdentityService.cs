using Liturg.Modules.Account.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Implementação do contrato inter-módulos de identidade administrativa exposto pelo módulo Account ao Backoffice (ADR-0041 e ADR-0042).
/// </summary>
public sealed class BackofficeIdentityService(
  IAccountRepository repository,
  IPasswordHasher passwordHasher,
  TimeProvider? timeProvider = null) : IBackofficeIdentityService
{
  private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

  private static readonly Error AdminCredentialsInvalid =
    new("backoffice.invalid_credentials", "E-mail ou senha incorretos.", ErrorType.Unauthorized);

  private static readonly Error AdminRoleRequired =
    new("backoffice.role_required", "Esta conta não possui permissão administrativa.", ErrorType.Forbidden);

  private static readonly Error OperatorNotFound =
    new("backoffice.operator_not_found", "Operador administrativo não encontrado.", ErrorType.Unauthorized);

  private static readonly Error BootstrapPasswordRequired =
    new(
      "backoffice.bootstrap_password_required",
      "A senha inicial do administrador de bootstrap é obrigatória quando a conta ainda não existe.",
      ErrorType.Validation);

  /// <inheritdoc />
  public async Task<Result<BackofficeOperatorIdentity>> VerifyAdminCredentialsAsync(
    string email,
    string password,
    CancellationToken cancellationToken)
  {
    var emailResult = AccountInputRules.NormalizeEmail(email);
    if (emailResult.IsFailure)
    {
      return Result.Failure<BackofficeOperatorIdentity>(AdminCredentialsInvalid);
    }

    var user = await repository.FindByEmailAsync(emailResult.Value, cancellationToken);
    if (user is null
        || string.IsNullOrEmpty(user.PasswordHash)
        || !passwordHasher.Verify(password, user.PasswordHash))
    {
      return Result.Failure<BackofficeOperatorIdentity>(AdminCredentialsInvalid);
    }

    if (user.IsSuspended)
    {
      return Result.Failure<BackofficeOperatorIdentity>(AccountErrors.AccountSuspended);
    }

    var identity = MapIdentity(user);
    if (!identity.IsAdministrativeRole)
    {
      return Result.Failure<BackofficeOperatorIdentity>(AdminRoleRequired);
    }

    await repository.UpdateLastLoginAsync(user.Id, _timeProvider.GetUtcNow(), cancellationToken);
    return Result.Success(identity);
  }

  /// <inheritdoc />
  public async Task<Result<BackofficeOperatorIdentity>> FindOperatorByIdAsync(
    Guid userId,
    CancellationToken cancellationToken)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<BackofficeOperatorIdentity>(OperatorNotFound);
    }

    var user = await repository.FindByIdAsync(userId, cancellationToken);
    if (user is null)
    {
      return Result.Failure<BackofficeOperatorIdentity>(OperatorNotFound);
    }

    return Result.Success(MapIdentity(user));
  }

  /// <inheritdoc />
  public async Task<Result<BootstrapAdminResult>> EnsureBootstrapAdminAsync(
    string? email,
    string? password,
    string? displayName,
    CancellationToken cancellationToken)
  {
    if (string.IsNullOrWhiteSpace(email))
    {
      return Result.Success(new BootstrapAdminResult(BootstrapAdminOutcome.Skipped, null));
    }

    var normalizedEmailResult = AccountInputRules.NormalizeEmail(email);
    if (normalizedEmailResult.IsFailure)
    {
      return Result.Failure<BootstrapAdminResult>(normalizedEmailResult.Error);
    }

    var normalizedEmail = normalizedEmailResult.Value;
    var existing = await repository.FindByEmailAsync(normalizedEmail, cancellationToken);
    if (existing is not null)
    {
      if (existing.Role == AccountRole.Admin)
      {
        return Result.Success(new BootstrapAdminResult(BootstrapAdminOutcome.AlreadyAdmin, MapIdentity(existing)));
      }

      var promoted = existing.WithRole(AccountRole.Admin);
      await repository.UpdateUserAsync(promoted, cancellationToken);
      return Result.Success(new BootstrapAdminResult(BootstrapAdminOutcome.Promoted, MapIdentity(promoted)));
    }

    if (string.IsNullOrWhiteSpace(password))
    {
      return Result.Failure<BootstrapAdminResult>(BootstrapPasswordRequired);
    }

    var passwordValidation = AccountInputRules.ValidatePassword(password);
    if (passwordValidation.IsFailure)
    {
      return Result.Failure<BootstrapAdminResult>(passwordValidation.Error);
    }

    var resolvedDisplayName = string.IsNullOrWhiteSpace(displayName)
      ? "Administrador LITURG"
      : displayName.Trim();

    var hash = passwordHasher.Hash(password);
    var created = await repository.CreateUserAsync(normalizedEmail, resolvedDisplayName, hash, cancellationToken);
    var adminUser = created.WithRole(AccountRole.Admin);
    await repository.UpdateUserAsync(adminUser, cancellationToken);

    return Result.Success(new BootstrapAdminResult(BootstrapAdminOutcome.Created, MapIdentity(adminUser)));
  }

  private static BackofficeOperatorIdentity MapIdentity(AccountUser user) =>
    new(
      user.Id,
      user.Email,
      user.DisplayName,
      user.Role.ToString(),
      user.IsSuspended);
}
