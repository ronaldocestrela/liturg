using Liturg.Modules.Bible.Domain;
using Liturg.Modules.Bible.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Tests.Unit.Bible;

/// <summary>
/// Verifica a composição inicial e metadados estruturais do módulo Bible.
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
}
