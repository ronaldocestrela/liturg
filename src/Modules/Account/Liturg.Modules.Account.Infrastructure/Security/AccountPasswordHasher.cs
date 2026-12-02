using Liturg.Modules.Account.Domain;
using Microsoft.AspNetCore.Identity;

namespace Liturg.Modules.Account.Infrastructure.Security;

/// <summary>
/// Hash de senha com PasswordHasher do ASP.NET Core.
/// </summary>
public sealed class AccountPasswordHasher : IPasswordHasher
{
  private readonly PasswordHasher<AccountUser> _hasher = new();

  /// <inheritdoc />
  public string Hash(string password) => _hasher.HashPassword(null!, password);

  /// <inheritdoc />
  public bool Verify(string password, string hash) =>
    _hasher.VerifyHashedPassword(null!, hash, password) != PasswordVerificationResult.Failed;
}