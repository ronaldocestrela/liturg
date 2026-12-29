using Liturg.Modules.Bible.Application;
using Liturg.Modules.Bible.Application.Challenge;
using Liturg.Modules.Bible.Application.Ingestion;
using Liturg.Modules.Bible.Application.Reading;
using Liturg.Modules.Bible.Domain;
using Liturg.Modules.Bible.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Tests.Unit.Bible;

/// <summary>
/// Verifica a composição e o registro de DI dos serviços e casos de uso do módulo Bible.
/// </summary>
public sealed class BibleModuleCompositionTests
{
  /// <summary>
  /// Garante que o registro de infraestrutura do módulo retorna a coleção de serviços sem falhar e expõe o schema <c>bible</c>.
  /// </summary>
  [Fact]
  public void AddBibleInfrastructure_registers_cleanly()
  {
    var services = new ServiceCollection();
    var configuration = new ConfigurationBuilder().Build();

    var returned = services.AddBibleInfrastructure(configuration);

    Assert.Same(services, returned);
    Assert.Equal("bible", BibleModule.SchemaName);
  }

  /// <summary>
  /// Garante que todos os casos de uso de ingestão, desafio e leitura do módulo <c>Bible</c> são registrados via <see cref="BibleApplicationServiceCollectionExtensions.AddBibleApplication"/>.
  /// </summary>
  [Fact]
  public void AddBibleApplication_registers_all_use_cases()
  {
    var services = new ServiceCollection();
    services.AddBibleApplication();

    var expectedTypes = new[]
    {
      typeof(IngestBibleCorpusCommand),
      typeof(StartBibleChallengeCommand),
      typeof(GetActiveBibleChallengeQuery),
      typeof(GetBibleChallengeScheduleQuery),
      typeof(GetBibleChapterTextQuery),
      typeof(GetBibleDayReadingQuery),
      typeof(SetChapterCompletionCommand),
      typeof(CompleteChallengeDayCommand),
      typeof(RecalculateBibleChallengePaceCommand),
      typeof(RestartBibleChallengeCommand),
      typeof(ListBibleChallengeCyclesQuery)
    };

    foreach (var expected in expectedTypes)
    {
      Assert.Contains(services, d => d.ServiceType == expected && d.Lifetime == ServiceLifetime.Scoped);
    }
  }
}
