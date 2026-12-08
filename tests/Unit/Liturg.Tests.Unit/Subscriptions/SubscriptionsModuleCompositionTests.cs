using Liturg.Modules.Subscriptions.Domain;
using Liturg.Modules.Subscriptions.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Tests.Unit.Subscriptions;

/// <summary>
/// Verifica a composição inicial e metadados estruturais do módulo Subscriptions.
/// </summary>
public sealed class SubscriptionsModuleCompositionTests
{
  /// <summary>
  /// Garante que o registro de infraestrutura do módulo retorna a coleção de serviços sem falhar.
  /// </summary>
  [Fact]
  public void AddSubscriptionsInfrastructure_registers_cleanly()
  {
    var services = new ServiceCollection();
    var configuration = new ConfigurationBuilder().Build();

    var returned = services.AddSubscriptionsInfrastructure(configuration);

    Assert.Same(services, returned);
    Assert.Equal("subscriptions", SubscriptionsModule.SchemaName);
  }
}
