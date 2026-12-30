using Liturg.Modules.Bible.Application.Challenge;
using Liturg.Modules.Bible.Application.Ingestion;
using Liturg.Modules.Bible.Application.Reading;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Modules.Bible.Application;

/// <summary>
/// Extensões de registro de serviços da camada Application do módulo <c>Bible</c>.
/// </summary>
public static class BibleApplicationServiceCollectionExtensions
{
  /// <summary>
  /// Registra os casos de uso e handlers de aplicação do módulo <c>Bible</c>.
  /// </summary>
  /// <param name="services">Coleção de serviços do host.</param>
  /// <returns>A própria instância de <see cref="IServiceCollection"/> para encadeamento.</returns>
  public static IServiceCollection AddBibleApplication(this IServiceCollection services)
  {
    ArgumentNullException.ThrowIfNull(services);

    services.AddScoped<IngestBibleCorpusCommand>();
    services.AddScoped<StartBibleChallengeCommand>();
    services.AddScoped<GetActiveBibleChallengeQuery>();
    services.AddScoped<GetBibleChallengeScheduleQuery>();
    services.AddScoped<GetBibleChapterTextQuery>();
    services.AddScoped<GetBibleStandardPlanDayRangeQuery>();
    services.AddScoped<GetBibleDayReadingQuery>();
    services.AddScoped<SetChapterCompletionCommand>();
    services.AddScoped<CompleteChallengeDayCommand>();
    services.AddScoped<RecalculateBibleChallengePaceCommand>();
    services.AddScoped<RestartBibleChallengeCommand>();
    services.AddScoped<ListBibleChallengeCyclesQuery>();

    return services;
  }
}
