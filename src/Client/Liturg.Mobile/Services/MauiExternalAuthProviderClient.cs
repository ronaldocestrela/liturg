using Liturg.Client.Shared.Abstractions;
using Liturg.SharedKernel;

namespace Liturg.Mobile.Services;

/// <summary>
/// Cliente MAUI para aquisição de id token OIDC via <see cref="WebAuthenticator"/> (Google, Microsoft e Apple).
/// </summary>
public sealed class MauiExternalAuthProviderClient : IExternalAuthProviderClient
{
  private const string CallbackUri = "liturg://auth/callback";

  /// <inheritdoc />
  public async Task<Result<string>> AcquireIdTokenAsync(
    string provider,
    string clientId,
    CancellationToken cancellationToken)
  {
    if (string.IsNullOrWhiteSpace(clientId))
    {
      return Result.Failure<string>(new Error(
        "account.provider_unavailable",
        "Entrada social indisponível no momento.",
        ErrorType.ExternalFailure));
    }

    var authorizeUri = BuildAuthorizeUri(provider, clientId);
    if (authorizeUri is null)
    {
      return Result.Failure<string>(new Error(
        "account.provider_unknown",
        "Provedor de entrada não suportado.",
        ErrorType.Validation));
    }

    try
    {
      var authResult = await WebAuthenticator.Default.AuthenticateAsync(
        new WebAuthenticatorOptions
        {
          Url = authorizeUri,
          CallbackUrl = new Uri(CallbackUri)
        });

      if (authResult.Properties.TryGetValue("id_token", out var idToken)
          && !string.IsNullOrWhiteSpace(idToken))
      {
        return Result.Success(idToken);
      }

      return Result.Failure<string>(new Error(
        "account.provider_token_invalid",
        "Não foi possível obter a identificação do provedor.",
        ErrorType.Validation));
    }
    catch (TaskCanceledException)
    {
      return Result.Failure<string>(new Error(
        "account.external_cancelled",
        "Entrada social cancelada.",
        ErrorType.Validation));
    }
    catch (Exception)
    {
      return Result.Failure<string>(new Error(
        "account.provider_unavailable",
        "Não foi possível concluir a entrada social neste dispositivo.",
        ErrorType.ExternalFailure));
    }
  }

  private static Uri? BuildAuthorizeUri(string provider, string clientId)
  {
    var nonce = Guid.NewGuid().ToString("N");
    var state = Guid.NewGuid().ToString("N");
    var encodedRedirect = Uri.EscapeDataString(CallbackUri);
    var encodedClient = Uri.EscapeDataString(clientId);

    return provider.Trim().ToLowerInvariant() switch
    {
      "google" => new Uri(
        $"https://accounts.google.com/o/oauth2/v2/auth?client_id={encodedClient}&redirect_uri={encodedRedirect}&response_type=id_token&scope=openid%20email%20profile&nonce={nonce}&state={state}&prompt=select_account"),
      "microsoft" => new Uri(
        $"https://login.microsoftonline.com/common/oauth2/v2.0/authorize?client_id={encodedClient}&redirect_uri={encodedRedirect}&response_type=id_token&response_mode=fragment&scope=openid%20email%20profile&nonce={nonce}&state={state}&prompt=select_account"),
      "apple" => new Uri(
        $"https://appleid.apple.com/auth/authorize?client_id={encodedClient}&redirect_uri={encodedRedirect}&response_type=id_token&response_mode=fragment&scope=openid&nonce={nonce}&state={state}"),
      _ => null
    };
  }
}
