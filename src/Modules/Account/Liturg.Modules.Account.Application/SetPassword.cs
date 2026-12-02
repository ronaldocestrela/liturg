using Liturg.Modules.Account.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Define ou altera senha de conta autenticada.
/// </summary>
public sealed class SetPassword(
  IAccountRepository repository,
  IPasswordHasher passwordHasher)
{
  /// <summary>
  /// Atualiza hash de senha.
  /// </summary>
  public async Task<Result> ExecuteAsync(
    Guid userId,
    string password,
    CancellationToken cancellationToken)
  {
    var passwordResult = AccountInputRules.ValidatePassword(password);
    if (passwordResult.IsFailure)
    {
      return passwordResult;
    }

    var user = await repository.FindByIdAsync(userId, cancellationToken);
    if (user is null)
    {
      return Result.Failure(AccountErrors.Unauthorized);
    }

    var updated = user with { PasswordHash = passwordHasher.Hash(password) };
    await repository.UpdateUserAsync(updated, cancellationToken);
    return Result.Success();
  }
}