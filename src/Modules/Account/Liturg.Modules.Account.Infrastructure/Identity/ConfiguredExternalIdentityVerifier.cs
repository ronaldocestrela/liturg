using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using Liturg.Modules.Account.Domain;
using Liturg.SharedKernel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;

namespace Liturg.Modules.Account.Infrastructure.Identity;

/// <summary>
/// Verificador de id token OIDC para Google, Microsoft e Apple via JWKS.
/// Em ambientes fora de produção, também aceita o prefixo sintético <c>test:</c> para testes determinísticos.
/// </summary>
public sealed class ConfiguredExternalIdentityVerifier(
  IConfiguration configuration,
  IHostEnvironment environment,
  IHttpClientFactory? httpClientFactory = null) : IExternalIdentityVerifier
{
  /// <summary>
  /// Nome do cliente HTTP tipado utilizado para obter documentos OIDC e chaves JWKS.
  /// </summary>
  public const string OidcHttpClientName = "ExternalOidc";

  private static readonly TimeSpan JwksCacheDuration = TimeSpan.FromHours(6);
  private readonly ConcurrentDictionary<ExternalProvider, CachedJwks> _jwksCache = new();
  private readonly JwtSecurityTokenHandler _tokenHandler = new() { MapInboundClaims = false };

  /// <inheritdoc />
  public async Task<Result<ExternalIdentityClaims>> VerifyAsync(
    ExternalProvider provider,
    string idToken,
    CancellationToken cancellationToken)
  {
    if (string.IsNullOrWhiteSpace(idToken))
    {
      return Result.Failure<ExternalIdentityClaims>(AccountErrors.ProviderTokenInvalid);
    }

    var sectionName = ResolveSectionName(provider);
    var section = configuration.GetSection($"Account:External:{sectionName}");
    if (!section.GetValue("Enabled", false))
    {
      return Result.Failure<ExternalIdentityClaims>(AccountErrors.ProviderUnavailable);
    }

    if (idToken.StartsWith("test:", StringComparison.Ordinal))
    {
      return environment.IsProduction()
        ? Result.Failure<ExternalIdentityClaims>(AccountErrors.ProviderTokenInvalid)
        : ParseTestToken(provider, idToken);
    }

    var clientId = section["ClientId"]?.Trim();
    if (string.IsNullOrWhiteSpace(clientId))
    {
      return Result.Failure<ExternalIdentityClaims>(AccountErrors.ProviderUnavailable);
    }

    var keysResult = await GetSigningKeysAsync(provider, forceRefresh: false, cancellationToken);
    if (keysResult.IsFailure)
    {
      return Result.Failure<ExternalIdentityClaims>(keysResult.Error);
    }

    var validation = ValidateJwt(provider, idToken, clientId, keysResult.Value);
    if (validation.Result.IsFailure && validation.ShouldRefreshKeys)
    {
      var refreshed = await GetSigningKeysAsync(provider, forceRefresh: true, cancellationToken);
      if (refreshed.IsSuccess)
      {
        validation = ValidateJwt(provider, idToken, clientId, refreshed.Value);
      }
    }

    return validation.Result;
  }

  private static Result<ExternalIdentityClaims> ParseTestToken(ExternalProvider provider, string idToken)
  {
    var payload = idToken["test:".Length..];
    var parts = payload.Split('|', 3);
    if (parts.Length < 2 || string.IsNullOrWhiteSpace(parts[0]))
    {
      return Result.Failure<ExternalIdentityClaims>(AccountErrors.ProviderTokenInvalid);
    }

    var email = parts[0].Trim();
    var name = string.IsNullOrWhiteSpace(parts[1]) ? email.Split('@')[0] : parts[1].Trim();
    var subject = parts.Length > 2 && !string.IsNullOrWhiteSpace(parts[2])
      ? parts[2].Trim()
      : $"{provider}-{email}";
    return Result.Success(new ExternalIdentityClaims(email, name, subject));
  }

  private (Result<ExternalIdentityClaims> Result, bool ShouldRefreshKeys) ValidateJwt(
    ExternalProvider provider,
    string idToken,
    string clientId,
    IReadOnlyCollection<SecurityKey> signingKeys)
  {
    var parameters = new TokenValidationParameters
    {
      ValidateIssuerSigningKey = true,
      IssuerSigningKeys = signingKeys,
      ValidateAudience = true,
      ValidAudience = clientId,
      ValidateLifetime = true,
      ClockSkew = TimeSpan.FromMinutes(2),
      ValidateIssuer = true,
      IssuerValidator = (issuer, securityToken, _) => ValidateIssuer(provider, issuer, securityToken)
    };

    try
    {
      var principal = _tokenHandler.ValidateToken(idToken, parameters, out _);
      var subject = principal.FindFirst("sub")?.Value;
      var email = principal.FindFirst("email")?.Value
        ?? (provider == ExternalProvider.Microsoft ? principal.FindFirst("preferred_username")?.Value : null);

      if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(email))
      {
        return (Result.Failure<ExternalIdentityClaims>(AccountErrors.ProviderTokenInvalid), false);
      }

      var rawName = principal.FindFirst("name")?.Value;
      var displayName = string.IsNullOrWhiteSpace(rawName)
        ? email.Split('@')[0]
        : rawName.Trim();

      return (Result.Success(new ExternalIdentityClaims(email.Trim(), displayName, subject.Trim())), false);
    }
    catch (SecurityTokenSignatureKeyNotFoundException)
    {
      return (Result.Failure<ExternalIdentityClaims>(AccountErrors.ProviderTokenInvalid), true);
    }
    catch (SecurityTokenException)
    {
      return (Result.Failure<ExternalIdentityClaims>(AccountErrors.ProviderTokenInvalid), false);
    }
    catch (ArgumentException)
    {
      return (Result.Failure<ExternalIdentityClaims>(AccountErrors.ProviderTokenInvalid), false);
    }
  }

  private static string ValidateIssuer(ExternalProvider provider, string issuer, SecurityToken token)
  {
    if (string.IsNullOrWhiteSpace(issuer))
    {
      throw new SecurityTokenInvalidIssuerException("Emissor ausente no id token.");
    }

    var isValid = provider switch
    {
      ExternalProvider.Google =>
        string.Equals(issuer, "https://accounts.google.com", StringComparison.Ordinal)
        || string.Equals(issuer, "accounts.google.com", StringComparison.Ordinal),
      ExternalProvider.Apple =>
        string.Equals(issuer, "https://appleid.apple.com", StringComparison.Ordinal),
      ExternalProvider.Microsoft => ValidateMicrosoftIssuer(issuer, token),
      _ => false
    };

    if (!isValid)
    {
      throw new SecurityTokenInvalidIssuerException($"Emissor '{issuer}' inválido para {provider}.");
    }

    return issuer;
  }

  private static bool ValidateMicrosoftIssuer(string issuer, SecurityToken token)
  {
    // Contas Entra ID / MSA multi-tenant emitem tokens com o tenant id (tid) no caminho do emissor.
    if (token is not JwtSecurityToken jwt)
    {
      return false;
    }

    var tenantId = jwt.Claims.FirstOrDefault(c => c.Type == "tid")?.Value;
    if (string.IsNullOrWhiteSpace(tenantId))
    {
      return false;
    }

    var expected = $"https://login.microsoftonline.com/{tenantId}/v2.0";
    return string.Equals(issuer, expected, StringComparison.OrdinalIgnoreCase);
  }

  private async Task<Result<IReadOnlyCollection<SecurityKey>>> GetSigningKeysAsync(
    ExternalProvider provider,
    bool forceRefresh,
    CancellationToken cancellationToken)
  {
    if (!forceRefresh
        && _jwksCache.TryGetValue(provider, out var cached)
        && cached.ExpiresAtUtc > DateTimeOffset.UtcNow)
    {
      return Result.Success(cached.Keys);
    }

    var discoveryUrl = ResolveDiscoveryUrl(provider);
    if (discoveryUrl is null)
    {
      return Result.Failure<IReadOnlyCollection<SecurityKey>>(AccountErrors.ProviderUnavailable);
    }

    try
    {
      using var client = CreateHttpClient();
      var discoveryJson = await client.GetStringAsync(discoveryUrl, cancellationToken);
      using var doc = JsonDocument.Parse(discoveryJson);
      if (!doc.RootElement.TryGetProperty("jwks_uri", out var jwksUriElement)
          || string.IsNullOrWhiteSpace(jwksUriElement.GetString()))
      {
        return Result.Failure<IReadOnlyCollection<SecurityKey>>(AccountErrors.ProviderUnavailable);
      }

      var jwksJson = await client.GetStringAsync(jwksUriElement.GetString()!, cancellationToken);
      var keySet = new JsonWebKeySet(jwksJson);
      IReadOnlyCollection<SecurityKey> keys = keySet.GetSigningKeys().ToArray();
      if (keys.Count == 0)
      {
        return Result.Failure<IReadOnlyCollection<SecurityKey>>(AccountErrors.ProviderUnavailable);
      }

      _jwksCache[provider] = new CachedJwks(keys, DateTimeOffset.UtcNow.Add(JwksCacheDuration));
      return Result.Success(keys);
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or ArgumentException)
    {
      return Result.Failure<IReadOnlyCollection<SecurityKey>>(AccountErrors.ProviderUnavailable);
    }
  }

  private HttpClient CreateHttpClient()
  {
    if (httpClientFactory is not null)
    {
      return httpClientFactory.CreateClient(OidcHttpClientName);
    }

    return new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
  }

  private static string ResolveSectionName(ExternalProvider provider) => provider switch
  {
    ExternalProvider.Google => "Google",
    ExternalProvider.Microsoft => "Microsoft",
    ExternalProvider.Apple => "Apple",
    _ => provider.ToString()
  };

  private static string? ResolveDiscoveryUrl(ExternalProvider provider) => provider switch
  {
    ExternalProvider.Google => "https://accounts.google.com/.well-known/openid-configuration",
    ExternalProvider.Microsoft => "https://login.microsoftonline.com/common/v2.0/.well-known/openid-configuration",
    ExternalProvider.Apple => "https://appleid.apple.com/.well-known/openid-configuration",
    _ => null
  };

  private sealed record CachedJwks(IReadOnlyCollection<SecurityKey> Keys, DateTimeOffset ExpiresAtUtc);
}
