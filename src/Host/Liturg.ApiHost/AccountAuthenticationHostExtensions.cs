using System.Security.Claims;
using System.Text;
using Liturg.Modules.Account.Infrastructure.Security;
using Liturg.Modules.Backoffice.Application;
using Liturg.Modules.Backoffice.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace Liturg.ApiHost;

/// <summary>
/// Autenticação JWT segregada para rotas do aplicativo público e rotas administrativas do Backoffice (ADR-0018 e ADR-0042).
/// </summary>
public static class AccountAuthenticationHostExtensions
{
  /// <summary>
  /// Configura os esquemas JwtBearer (<c>Bearer</c> para <c>liturg-clients</c> e <c>BackofficeBearer</c> para <c>liturg-backoffice</c>)
  /// e as políticas RBAC do Backoffice (<c>BackofficeRead</c>, <c>BackofficeSupport</c> e <c>BackofficeAdmin</c>).
  /// </summary>
  /// <param name="services">Coleção de serviços do host.</param>
  /// <param name="configuration">Configuração da aplicação.</param>
  /// <returns>A própria instância de <see cref="IServiceCollection"/> para encadeamento.</returns>
  public static IServiceCollection AddAccountAuthentication(
    this IServiceCollection services,
    IConfiguration configuration)
  {
    var accountJwt = configuration.GetSection("Account:Jwt").Get<AccountJwtOptions>()
      ?? new AccountJwtOptions();

    var backofficeJwt = configuration.GetSection(BackofficeJwtOptions.SectionName).Get<BackofficeJwtOptions>()
      ?? new BackofficeJwtOptions();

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
          IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(accountJwt.SigningKey)),
          ClockSkew = TimeSpan.FromMinutes(1)
        };
      })
      .AddJwtBearer(BackofficeAuthConstants.AuthenticationScheme, options =>
      {
        options.TokenValidationParameters = new TokenValidationParameters
        {
          ValidateIssuer = true,
          ValidIssuer = BackofficeAuthConstants.Issuer,
          ValidateAudience = true,
          ValidAudience = BackofficeAuthConstants.Audience,
          ValidateLifetime = true,
          ValidateIssuerSigningKey = true,
          IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(backofficeJwt.SigningKey)),
          RoleClaimType = ClaimTypes.Role,
          ClockSkew = TimeSpan.FromMinutes(1)
        };
      });

    services.AddAuthorizationBuilder()
      .AddPolicy(
        BackofficeAuthConstants.PolicyRead,
        policy => policy
          .AddAuthenticationSchemes(BackofficeAuthConstants.AuthenticationScheme)
          .RequireAuthenticatedUser()
          .RequireRole(BackofficeAuthConstants.ReadRoles))
      .AddPolicy(
        BackofficeAuthConstants.PolicySupport,
        policy => policy
          .AddAuthenticationSchemes(BackofficeAuthConstants.AuthenticationScheme)
          .RequireAuthenticatedUser()
          .RequireRole(BackofficeAuthConstants.SupportRoles))
      .AddPolicy(
        BackofficeAuthConstants.PolicyAdmin,
        policy => policy
          .AddAuthenticationSchemes(BackofficeAuthConstants.AuthenticationScheme)
          .RequireAuthenticatedUser()
          .RequireRole(BackofficeAuthConstants.AdminRoles));

    return services;
  }
}
