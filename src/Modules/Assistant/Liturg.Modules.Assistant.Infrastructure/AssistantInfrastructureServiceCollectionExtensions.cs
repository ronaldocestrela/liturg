using Liturg.Modules.Assistant.Application.Chat;
using Liturg.Modules.Assistant.Application.Knowledge;
using Liturg.Modules.Assistant.Application.Observability;
using Liturg.Modules.Assistant.Application.Options;
using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.Modules.Assistant.Domain.Knowledge;
using Liturg.Modules.Assistant.Infrastructure.Ai;
using Liturg.Modules.Assistant.Infrastructure.Observability;
using Liturg.Modules.Assistant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Liturg.Modules.Assistant.Infrastructure;

/// <summary>
/// Composição de serviços de infraestrutura, persistência vetorial e aplicação do módulo Assistant.
/// </summary>
public static class AssistantInfrastructureServiceCollectionExtensions
{
  /// <summary>
  /// Registra os serviços do módulo do assistente conversacional no container de injeção de dependências.
  /// </summary>
  /// <param name="services">Coleção de serviços do host.</param>
  /// <param name="configuration">Configuração da aplicação.</param>
  /// <returns>A própria instância de <see cref="IServiceCollection"/> para encadeamento.</returns>
  public static IServiceCollection AddAssistantInfrastructure(
    this IServiceCollection services,
    IConfiguration configuration)
  {
    ArgumentNullException.ThrowIfNull(services);
    ArgumentNullException.ThrowIfNull(configuration);

    services.Configure<AssistantAiOptions>(configuration.GetSection(AssistantAiOptions.SectionName));
    services.TryAddSingleton(sp => sp.GetRequiredService<IOptions<AssistantAiOptions>>().Value);
    services.TryAddSingleton(TimeProvider.System);

    var connectionString = configuration.GetConnectionString("Liturg");
    if (!string.IsNullOrWhiteSpace(connectionString))
    {
      services.AddDbContext<AssistantDbContext>(options =>
        options.UseSqlServer(
          connectionString,
          sql => sql.MigrationsAssembly(typeof(AssistantDbContext).Assembly.GetName().Name)));
    }

    var timeoutSeconds = configuration.GetValue($"{AssistantAiOptions.SectionName}:HttpTimeoutSeconds", 30);
    services.AddHttpClient(
      OpenAiCompatibleEmbeddingGenerator.HttpClientName,
      client => client.Timeout = TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 5, 120)));

    services.AddHttpClient(
      OpenAiCompatibleChatClient.HttpClientName,
      client => client.Timeout = TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 15, 180)));

    services.TryAddSingleton<IEmbeddingGenerator<string, Embedding<float>>, OpenAiCompatibleEmbeddingGenerator>();
    services.TryAddSingleton<IChatClient, OpenAiCompatibleChatClient>();
    services.TryAddSingleton<AssistantTelemetry>();
    services.TryAddSingleton<IAssistantObservabilityLogger, StructuredAssistantObservabilityLogger>();

    services.AddScoped<IKnowledgeChunkRepository, SqlKnowledgeChunkRepository>();
    services.AddScoped<IKnowledgeSearchRepository, SqlKnowledgeSearchRepository>();
    services.AddScoped<IChatSessionRepository, SqlChatSessionRepository>();
    services.AddScoped<ILlmUsageEventRepository, SqlLlmUsageEventRepository>();
    services.AddScoped<ILlmUsageAnalyticsRepository, SqlLlmUsageAnalyticsRepository>();
    services.AddScoped<IAssistantQuotaOverrideRepository, SqlAssistantQuotaOverrideRepository>();
    services.AddScoped<IAssistantQuotaOverrideService, AssistantQuotaOverrideService>();
    services.AddScoped<IAssistantUsageAnalyticsService, AssistantUsageAnalyticsService>();

    services.AddScoped<ValidateKnowledgeCorpusQuery>();
    services.AddScoped<IngestKnowledgeCorpusCommand>();
    services.AddScoped<SearchKnowledgeQuery>();
    services.AddScoped<EvaluateKnowledgeRetrievalCommand>();

    services.AddScoped<CreateChatSessionCommand>();
    services.AddScoped<ListUserSessionsQuery>();
    services.AddScoped<GetSessionMessagesQuery>();
    services.AddScoped<DeleteChatSessionCommand>();
    services.AddScoped<StreamAssistantReplyQuery>();
    services.AddScoped<AskAssistantCommand>();

    return services;
  }
}
