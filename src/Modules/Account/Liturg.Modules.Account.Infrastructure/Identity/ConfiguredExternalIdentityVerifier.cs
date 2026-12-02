using Liturg.Modules.Account.Domain;
using Liturg.SharedKernel;
using Microsoft.Extensions.Configuration;

namespace Liturg.Modules.Account.Infrastructure.Identity;

/// <summary>
/// Verificador de id token; em desenvolvimento aceita prefixo de teste.
/// </summary>
public sealed class ConfiguredExternalIdentityVerifier(IConfiguration configuration) : IExternalIdentityVerifier
{
  /// <inheritdoc />
  public Task<Result<ExternalIdentityClaims>> VerifyAsync(
    ExternalProvider provider,
    string idToken,
    CancellationToken cancellationToken)
  {
    var sectionName = provider switch
    {
      ExternalProvider.Google => "Google",
      ExternalProvider.Microsoft => "Microsoft",
      ExternalProvider.Apple => "Apple",
      _ => provider.ToString()
    };
    var section = configuration.GetSection($"Account:External:{sectionName}");
    if (!section.GetValue("Enabled", false))
    {
      return Task.FromResult(Result.Failure<ExternalIdentityClaims>(AccountErrors.ProviderUnavailable));
    }

    if (idToken.StartsWith("test:", StringComparison.Ordinal))
    {
      var payload = idToken["test:".Length..];
      var parts = payload.Split('|', 3);
      if (parts.Length < 2)
      {
        return Task.FromResult(Result.Failure<ExternalIdentityClaims>(AccountErrors.ProviderTokenInvalid));
      }

      var email = parts[0];
      var name = parts.Length > 1 ? parts[1] : email;
      var subject = parts.Length > 2 ? parts[2] : $"{provider}-{email}";
      return Task.FromResult(Result.Success(new ExternalIdentityClaims(email, name, subject)));
    }

    return Task.FromResult(Result.Failure<ExternalIdentityClaims>(AccountErrors.ProviderTokenInvalid));
  }
}