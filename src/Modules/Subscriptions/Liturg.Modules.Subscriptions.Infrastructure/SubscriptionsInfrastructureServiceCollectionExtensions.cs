using Liturg.Modules.Subscriptions.Application;
using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.Modules.Subscriptions.Application.Observability;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.Modules.Subscriptions.Infrastructure.Persistence;
using Liturg.Modules.Subscriptions.Infrastructure.Providers;
using Liturg.Modules.Subscriptions.Infrastructure.Providers.Stripe;
using Liturg.Modules.Subscriptions.Infrastructure.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Liturg.Modules.Subscriptions.Infrastructure;

/// <summary>
/// Composição de serviços de infraestrutura, autorização e aplicação do módulo Subscriptions.
/// </summary>
public static class SubscriptionsInfrastructureServiceCollectionExtensions
{
  /// <summary>
  /// Registra os serviços do módulo de assinaturas no container de injeção de dependências.
  /// </summary>
  /// <param name="services">Coleção de serviços do host.</param>
  /// <param name="configuration">Configuração da aplicação.</param>
  /// <returns>A própria instância de <see cref="IServiceCollection"/> para encadeamento.</returns>
  public static IServiceCollection AddSubscriptionsInfrastructure(
    this IServiceCollection services,
    IConfiguration configuration)
  {
    ArgumentNullException.ThrowIfNull(services);
    ArgumentNullException.ThrowIfNull(configuration);

    services.Configure<SubscriptionsOptions>(configuration.GetSection(SubscriptionsOptions.SectionName));
    services.TryAddSingleton(TimeProvider.System);
    services.TryAddSingleton<SubscriptionsTelemetry>();

    var connectionString = configuration.GetConnectionString("Liturg");
    if (!string.IsNullOrWhiteSpace(connectionString))
    {
      services.AddDbContext<SubscriptionsDbContext>(options =>
        options.UseSqlServer(
          connectionString,
          sql => sql.MigrationsAssembly(typeof(SubscriptionsDbContext).Assembly.GetName().Name)));
    }

    services.AddHttpClient(
      ConfiguredSubscriptionReceiptVerifier.ProvidersHttpClientName,
      client => client.Timeout = TimeSpan.FromSeconds(5));

    services.AddScoped<ISubscriptionRepository, SqlSubscriptionRepository>();
    services.AddScoped<IBillingCustomerRepository, SqlBillingCustomerRepository>();
    services.AddSingleton<IPaymentPlanCatalog, ConfiguredPaymentPlanCatalog>();
    services.AddSingleton<StripeClientFactory>();
    services.AddScoped<IPaymentCheckoutGateway, StripePaymentCheckoutGateway>();
    services.AddScoped<IPaymentCustomerPortalGateway, StripePaymentCustomerPortalGateway>();
    services.AddScoped<ISubscriptionReconciliationGateway, StripeSubscriptionReconciliationGateway>();
    services.AddScoped<ISubscriptionWebhookEnricher, StripeWebhookEnricher>();
    services.AddScoped<ISubscriptionReceiptVerifier, ConfiguredSubscriptionReceiptVerifier>();
    services.AddSingleton<ISubscriptionWebhookVerifier, ConfiguredSubscriptionWebhookVerifier>();

    services.AddScoped<ISubscriptionAccessService, SubscriptionAccessService>();
    services.AddScoped<ISubscriptionAdminService, SubscriptionAdminService>();
    services.AddScoped<GetCurrentSubscriptionQuery>();
    services.AddScoped<ListSubscriptionPlansQuery>();
    services.AddScoped<CreateSubscriptionCheckoutCommand>();
    services.AddScoped<CreateCustomerPortalSessionCommand>();
    services.AddScoped<VerifyAndSyncStoreReceiptCommand>();
    services.AddScoped<ProcessSubscriptionWebhookCommand>();

    services.AddAuthorizationBuilder()
      .AddPolicy(
        SubscriptionPolicies.RequireActiveSubscription,
        policy => policy
          .RequireAuthenticatedUser()
          .AddRequirements(new ActiveSubscriptionRequirement()));

    services.AddScoped<IAuthorizationHandler, ActiveSubscriptionAuthorizationHandler>();
    services.AddSingleton<IAuthorizationMiddlewareResultHandler, SubscriptionAuthorizationMiddlewareResultHandler>();

    return services;
  }
}
