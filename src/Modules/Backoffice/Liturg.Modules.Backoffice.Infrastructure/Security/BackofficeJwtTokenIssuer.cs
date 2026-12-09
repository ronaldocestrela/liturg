using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Liturg.Modules.Backoffice.Application;
using Liturg.Modules.Backoffice.Domain;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Liturg.Modules.Backoffice.Infrastructure.Security;

/// <summary>
/// Emissor de JWT administrativo com audiência <c>liturg-backoffice</c> e claim <c>role</c> (ADR-0042).
/// </summary>
public sealed class BackofficeJwtTokenIssuer(
  IOptions<BackofficeJwtOptions> options,
  TimeProvider? timeProvider = null) : IBackofficeTokenIssuer
{
  private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

  /// <inheritdoc />
  public BackofficeTokenPair IssueTokenPair(Guid userId, string email, string displayName, string role)
  {
    var jwtOptions = options.Value;
    var accessMinutes = Math.Clamp(jwtOptions.AccessLifetimeMinutes, 1, 60);
    var refreshDays = Math.Clamp(jwtOptions.RefreshLifetimeDays, 1, 30);
    var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
    var expires = nowUtc.AddMinutes(accessMinutes);

    var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey));
    var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

    var claims = new[]
    {
      new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
      new Claim(JwtRegisteredClaimNames.Email, email),
      new Claim("name", displayName),
      new Claim(ClaimTypes.Role, role),
      new Claim("role", role)
    };

    var token = new JwtSecurityToken(
      issuer: BackofficeAuthConstants.Issuer,
      audience: BackofficeAuthConstants.Audience,
      claims: claims,
      notBefore: nowUtc,
      expires: expires,
      signingCredentials: credentials);

    var access = new JwtSecurityTokenHandler().WriteToken(token);
    var refresh = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    return new BackofficeTokenPair(access, refresh, accessMinutes * 60, refreshDays);
  }

  /// <inheritdoc />
  public string HashRefreshToken(string refreshToken)
  {
    var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken));
    return Convert.ToHexString(bytes);
  }
}
