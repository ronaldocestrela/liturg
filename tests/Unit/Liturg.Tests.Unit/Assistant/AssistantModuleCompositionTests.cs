using Liturg.Modules.Assistant.Domain;
using Liturg.Modules.Assistant.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Tests.Unit.Assistant;

/// <summary>
/// Verifica a composição inicial e metadados estruturais do módulo Assistant.
/// </summary>
public sealed class AssistantModuleCompositionTests
{
  /// <summary>
  /// Garante que o registro de infraestrutura do módulo retorna a coleção de serviços sem falhar.
  /// </summary>
  [Fact]
  public void AddAssistantInfrastructure_registers_cleanly()
  {
    var services = new ServiceCollection();
    var configuration = new ConfigurationBuilder().Build();

    var returned = services.AddAssistantInfrastructure(configuration);

    Assert.Same(services, returned);
    Assert.Equal("assistant", AssistantModule.SchemaName);
  }
}
