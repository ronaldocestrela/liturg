using Liturg.Modules.Account.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Cadastro com e-mail e senha.
/// </summary>
public sealed class RegisterAccount(
  IAccountRepository repository,
  IPasswordHasher passwordHasher,
  ITokenIssuer tokenIssuer,
  TimeProvider? timeProvider = null)
{
  private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
  /// <summary>
  /// Cria conta e devolve tokens.
  /// </summary>
  public async Task<Result<SessionResponse>> ExecuteAsync(
    string email,
    string password,
    string displayName,
    CancellationToken cancellationToken)
  {
    var emailResult = AccountInputRules.NormalizeEmail(email);
    if (emailResult.IsFailure)
    {
      return Result.Failure<SessionResponse>(emailResult.Error);
    }

    var passwordResult = AccountInputRules.ValidatePassword(password);
    if (passwordResult.IsFailure)
    {
      return Result.Failure<SessionResponse>(passwordResult.Error);
    }

    var nameResult = AccountInputRules.ValidateDisplayName(displayName);
    if (nameResult.IsFailure)
    {
      return Result.Failure<SessionResponse>(nameResult.Error);
    }

    var existing = await repository.FindByEmailAsync(emailResult.Value, cancellationToken);
    if (existing is not null)
    {
      return Result.Failure<SessionResponse>(AccountErrors.EmailTaken);
    }

    var user = await repository.CreateUserAsync(
      emailResult.Value,
      nameResult.Value,
      passwordHasher.Hash(password),
      cancellationToken);

    var pair = tokenIssuer.IssueTokenPair(user);
    await StoreRefreshAsync(user.Id, pair.RefreshToken, cancellationToken);
    return Result.Success(SessionResponseMapping.From(user, pair));
  }

  private async Task StoreRefreshAsync(Guid userId, string refreshToken, CancellationToken cancellationToken)
  {
    var hash = tokenIssuer.HashRefreshToken(refreshToken);
    var expires = _timeProvider.GetUtcNow().AddDays(30);
    await repository.StoreRefreshTokenAsync(userId, hash, expires, cancellationToken);
  }
}