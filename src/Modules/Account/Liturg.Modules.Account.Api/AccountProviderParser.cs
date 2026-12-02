using Liturg.Modules.Account.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Account.Api;

/// <summary>
/// Interpreta provedor na rota.
/// </summary>
public static class AccountProviderParser
{
  /// <summary>
  /// Converte token de rota para enum.
  /// </summary>
  public static Result<ExternalProvider> Parse(string? routeValue)
  {
    return routeValue?.Trim().ToLowerInvariant() switch
    {
      "google" => Result.Success(ExternalProvider.Google),
      "microsoft" => Result.Success(ExternalProvider.Microsoft),
      "apple" => Result.Success(ExternalProvider.Apple),
      _ => Result.Failure<ExternalProvider>(AccountErrors.ProviderUnknown)
    };
  }
}