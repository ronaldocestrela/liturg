using System.Text;
using Liturg.Modules.Account.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace Liturg.ApiHost;

/// <summary>
/// Autenticação JWT para rotas de conta.
/// </summary>
public static class AccountAuthenticationHostExtensions
{
  /// <summary>
  /// Configura JwtBearer com chave do módulo Account.
  /// </summary>
  public static IServiceCollection AddAccountAuthentication(
    this IServiceCollection services,
    IConfiguration configuration)
  {
    var jwt = configuration.GetSection("Account:Jwt").Get<AccountJwtOptions>()
      ?? new AccountJwtOptions();

    services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
      .AddJwtBearer(options =>
      {
        options.TokenValidationParameters = new TokenValidationParameters
        {
          ValidateIssuer = true,
          ValidIssuer = "liturg",
          ValidateAudience = true,
          ValidAudience = "liturg-clients",
          ValidateLifetime = true,
          ValidateIssuerSigningKey = true,
          IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
          ClockSkew = TimeSpan.FromMinutes(1)
        };
      });

    services.AddAuthorization();
    return services;
  }
}