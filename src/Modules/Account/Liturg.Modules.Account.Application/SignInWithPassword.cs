using Liturg.Modules.Account.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Entrada por e-mail e senha.
/// </summary>
public sealed class SignInWithPassword(
  IAccountRepository repository,
  IPasswordHasher passwordHasher,
  ITokenIssuer tokenIssuer)
{
  /// <summary>
  /// Valida credenciais e emite tokens.
  /// </summary>
  public async Task<Result<SessionResponse>> ExecuteAsync(
    string email,
    string password,
    CancellationToken cancellationToken)
  {
    var emailResult = AccountInputRules.NormalizeEmail(email);
    if (emailResult.IsFailure)
    {
      return Result.Failure<SessionResponse>(AccountErrors.InvalidCredentials);
    }

    var user = await repository.FindByEmailAsync(emailResult.Value, cancellationToken);
    if (user is null || string.IsNullOrEmpty(user.PasswordHash) ||
        !passwordHasher.Verify(password, user.PasswordHash))
    {
      return Result.Failure<SessionResponse>(AccountErrors.InvalidCredentials);
    }

    var pair = tokenIssuer.IssueTokenPair(user);
    var hash = tokenIssuer.HashRefreshToken(pair.RefreshToken);
    await repository.StoreRefreshTokenAsync(
      user.Id,
      hash,
      DateTimeOffset.UtcNow.AddDays(30),
      cancellationToken);

    return Result.Success(SessionResponseMapping.From(user, pair));
  }
}