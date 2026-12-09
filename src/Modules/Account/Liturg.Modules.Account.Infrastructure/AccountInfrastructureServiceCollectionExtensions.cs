using Liturg.Modules.Account.Application;
using Liturg.Modules.Account.Domain;
using Liturg.Modules.Account.Infrastructure.Identity;
using Liturg.Modules.Account.Infrastructure.Persistence;
using Liturg.Modules.Account.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Liturg.Modules.Account.Infrastructure;

/// <summary>
/// Composição do módulo Account.
/// </summary>
public static class AccountInfrastructureServiceCollectionExtensions
{
  /// <summary>
  /// Registra persistência, segurança e casos de uso.
  /// </summary>
  public static IServiceCollection AddAccountInfrastructure(
    this IServiceCollection services,
    IConfiguration configuration)
  {
    var connectionString = configuration.GetConnectionString("Liturg")
      ?? throw new InvalidOperationException("ConnectionStrings:Liturg é obrigatória.");

    services.Configure<AccountJwtOptions>(configuration.GetSection("Account:Jwt"));

    services.AddDbContext<AccountDbContext>(options =>
      options.UseSqlServer(
        connectionString,
        sql => sql.MigrationsAssembly(typeof(AccountDbContext).Assembly.GetName().Name)));

    services.TryAddSingleton(TimeProvider.System);
    services.AddScoped<IAccountRepository, SqlAccountRepository>();
    services.AddSingleton<IPasswordHasher, AccountPasswordHasher>();
    services.AddSingleton<ITokenIssuer, JwtTokenIssuer>();
    services.AddHttpClient(
      ConfiguredExternalIdentityVerifier.OidcHttpClientName,
      client => client.Timeout = TimeSpan.FromSeconds(5));
    services.AddSingleton<IExternalIdentityVerifier, ConfiguredExternalIdentityVerifier>();

    services.AddScoped<RegisterAccount>();
    services.AddScoped<SignInWithPassword>();
    services.AddScoped<SignInWithExternal>();
    services.AddScoped<RefreshSession>();
    services.AddScoped<SignOutAccount>();
    services.AddScoped<SetPassword>();
    services.AddScoped<GetFavorites>();
    services.AddScoped<PutFavorites>();
    services.AddScoped<GetPreferences>();
    services.AddScoped<PutPreferences>();
    services.AddScoped<GetRosaryProgress>();
    services.AddScoped<PutRosaryProgress>();
    services.AddScoped<GetCompletions>();
    services.AddScoped<AppendCompletions>();
    services.AddScoped<GetDevotionalActivities>();
    services.AddScoped<AppendDevotionalActivities>();
    services.AddScoped<IBackofficeIdentityService, BackofficeIdentityService>();
    services.AddScoped<IAccountAdminService, AccountAdminService>();

    return services;
  }
}