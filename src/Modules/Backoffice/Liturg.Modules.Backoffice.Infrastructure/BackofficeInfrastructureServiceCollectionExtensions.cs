using Liturg.Modules.Backoffice.Application;
using Liturg.Modules.Backoffice.Application.Audit;
using Liturg.Modules.Backoffice.Application.Llm;
using Liturg.Modules.Backoffice.Application.Users;
using Liturg.Modules.Backoffice.Domain;
using Liturg.Modules.Backoffice.Infrastructure.Persistence;
using Liturg.Modules.Backoffice.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Liturg.Modules.Backoffice.Infrastructure;

/// <summary>
/// Composição de serviços de infraestrutura, segurança e casos de uso do módulo Backoffice (ADR-0041 e ADR-0042).
/// </summary>
public static class BackofficeInfrastructureServiceCollectionExtensions
{
  /// <summary>
  /// Registra persistência SQL Server (<c>backoffice</c>), emissor JWT segregado e casos de uso administrativos.
  /// </summary>
  /// <param name="services">Coleção de serviços do host.</param>
  /// <param name="configuration">Configuração da aplicação.</param>
  /// <returns>A própria instância de <see cref="IServiceCollection"/> para encadeamento.</returns>
  public static IServiceCollection AddBackofficeInfrastructure(
    this IServiceCollection services,
    IConfiguration configuration)
  {
    ArgumentNullException.ThrowIfNull(services);
    ArgumentNullException.ThrowIfNull(configuration);

    var connectionString = configuration.GetConnectionString("Liturg")
      ?? throw new InvalidOperationException("ConnectionStrings:Liturg é obrigatória.");

    services.Configure<BackofficeJwtOptions>(configuration.GetSection(BackofficeJwtOptions.SectionName));
    services.Configure<BackofficeBootstrapAdminOptions>(configuration.GetSection(BackofficeBootstrapAdminOptions.SectionName));

    services.AddDbContext<BackofficeDbContext>(options =>
      options.UseSqlServer(
        connectionString,
        sql => sql.MigrationsAssembly(typeof(BackofficeDbContext).Assembly.GetName().Name)));

    services.TryAddSingleton(TimeProvider.System);
    services.AddScoped<IAdminAuditLogRepository, SqlAdminAuditLogRepository>();
    services.AddScoped<IBackofficeRefreshTokenRepository, SqlBackofficeRefreshTokenRepository>();
    services.AddSingleton<IBackofficeTokenIssuer, BackofficeJwtTokenIssuer>();

    services.AddScoped<SignInBackofficeOperator>();
    services.AddScoped<RefreshBackofficeSession>();
    services.AddScoped<SignOutBackofficeOperator>();
    services.AddScoped<GetCurrentBackofficeOperator>();
    services.AddScoped<AuditedAdminActionExecutor>();
    services.AddScoped<BootstrapBackofficeAdmin>();

    services.AddScoped<ListAdminUsersQuery>();
    services.AddScoped<GetAdminUserDetailQuery>();
    services.AddScoped<SuspendAdminUserCommand>();
    services.AddScoped<ReactivateAdminUserCommand>();
    services.AddScoped<RevokeAdminUserSessionsCommand>();
    services.AddScoped<ChangeAdminUserRoleCommand>();
    services.AddScoped<OverrideAdminUserSubscriptionCommand>();
    services.AddScoped<ReconcileAdminUserSubscriptionCommand>();
    services.AddScoped<SetAdminUserLlmQuotaCommand>();
    services.AddScoped<ListAdminAuditLogsQuery>();

    services.AddScoped<GetAdminLlmOverviewQuery>();
    services.AddScoped<GetAdminLlmTimeseriesQuery>();
    services.AddScoped<GetAdminLlmByModelQuery>();
    services.AddScoped<GetAdminLlmTopUsersQuery>();
    services.AddScoped<ListAdminLlmAnomaliesQuery>();
    services.AddScoped<ExportAdminLlmUsageCsvQuery>();

    return services;
  }
}
