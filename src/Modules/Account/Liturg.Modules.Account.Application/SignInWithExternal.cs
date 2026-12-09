using Liturg.Modules.Account.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Entrada por provedor social.
/// </summary>
public sealed class SignInWithExternal(
  IAccountRepository repository,
  IExternalIdentityVerifier verifier,
  ITokenIssuer tokenIssuer,
  TimeProvider? timeProvider = null)
{
  private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
  /// <summary>
  /// Valida id token e associa ou cria conta.
  /// </summary>
  public async Task<Result<SessionResponse>> ExecuteAsync(
    ExternalProvider provider,
    string idToken,
    CancellationToken cancellationToken)
  {
    var claimsResult = await verifier.VerifyAsync(provider, idToken, cancellationToken);
    if (claimsResult.IsFailure)
    {
      return claimsResult.Error.Code == AccountErrors.ProviderUnavailable.Code
        ? Result.Failure<SessionResponse>(AccountErrors.ProviderUnavailable)
        : Result.Failure<SessionResponse>(AccountErrors.ProviderTokenInvalid);
    }

    var claims = claimsResult.Value;
    var emailResult = AccountInputRules.NormalizeEmail(claims.Email);
    if (emailResult.IsFailure)
    {
      return Result.Failure<SessionResponse>(AccountErrors.ProviderTokenInvalid);
    }

    var displayName = string.IsNullOrWhiteSpace(claims.DisplayName)
      ? emailResult.Value.Split('@')[0]
      : claims.DisplayName.Trim();

    var byExternal = await repository.FindByExternalAsync(provider, claims.Subject, cancellationToken);
    AccountUser user;
    if (byExternal is not null)
    {
      user = byExternal;
    }
    else
    {
      var byEmail = await repository.FindByEmailAsync(emailResult.Value, cancellationToken);
      if (byEmail is null)
      {
        user = await repository.CreateUserAsync(
          emailResult.Value,
          displayName,
          passwordHash: null,
          cancellationToken);
      }
      else
      {
        user = byEmail;
      }

      await repository.LinkExternalAsync(user.Id, provider, claims.Subject, cancellationToken);
    }

    if (user.IsSuspended)
    {
      return Result.Failure<SessionResponse>(AccountErrors.AccountSuspended);
    }

    var nowUtc = _timeProvider.GetUtcNow();
    await repository.UpdateLastLoginAsync(user.Id, nowUtc, cancellationToken);

    var pair = tokenIssuer.IssueTokenPair(user);
    var hash = tokenIssuer.HashRefreshToken(pair.RefreshToken);
    await repository.StoreRefreshTokenAsync(
      user.Id,
      hash,
      nowUtc.AddDays(30),
      cancellationToken);

    return Result.Success(SessionResponseMapping.From(user, pair));
  }
}