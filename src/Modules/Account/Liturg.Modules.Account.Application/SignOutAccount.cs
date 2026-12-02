using Liturg.Modules.Account.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Encerra sessão revogando refresh.
/// </summary>
public sealed class SignOutAccount(IAccountRepository repository, ITokenIssuer tokenIssuer)
{
  /// <summary>
  /// Revoga o refresh informado.
  /// </summary>
  public async Task<Result> ExecuteAsync(string refreshToken, CancellationToken cancellationToken)
  {
    if (string.IsNullOrWhiteSpace(refreshToken))
    {
      return Result.Success();
    }

    var hash = tokenIssuer.HashRefreshToken(refreshToken);
    await repository.RevokeRefreshTokenAsync(hash, cancellationToken);
    return Result.Success();
  }
}