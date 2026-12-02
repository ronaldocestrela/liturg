using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Liturg.Modules.Account.Domain;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Liturg.Modules.Account.Infrastructure.Security;

/// <summary>
/// Emissão de JWT e refresh opaco.
/// </summary>
public sealed class JwtTokenIssuer(IOptions<AccountJwtOptions> options) : ITokenIssuer
{
  /// <inheritdoc />
  public TokenPair IssueTokenPair(AccountUser user)
  {
    var jwtOptions = options.Value;
    var expires = DateTime.UtcNow.AddMinutes(jwtOptions.AccessLifetimeMinutes);
    var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey));
    var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

    var claims = new[]
    {
      new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
      new Claim(JwtRegisteredClaimNames.Email, user.Email),
      new Claim("name", user.DisplayName)
    };

    var token = new JwtSecurityToken(
      issuer: "liturg",
      audience: "liturg-clients",
      claims: claims,
      expires: expires,
      signingCredentials: credentials);

    var access = new JwtSecurityTokenHandler().WriteToken(token);
    var refresh = CreateRefreshToken();
    return new TokenPair(access, refresh, jwtOptions.AccessLifetimeMinutes * 60);
  }

  /// <inheritdoc />
  public string CreateRefreshToken()
  {
    var bytes = RandomNumberGenerator.GetBytes(32);
    return Convert.ToBase64String(bytes);
  }

  /// <inheritdoc />
  public string HashRefreshToken(string refreshToken)
  {
    var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken));
    return Convert.ToHexString(bytes);
  }
}