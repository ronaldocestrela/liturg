using System.Net;
using Liturg.Tests.Integration.Infrastructure;

namespace Liturg.Tests.Integration.Subscriptions;

/// <summary>
/// Valida que o host inicializa com o módulo Subscriptions composto e expõe OpenAPI e saúde normalmente.
/// </summary>
[Collection(nameof(SqlIntegrationCollection))]
public sealed class SubscriptionsHostSmokeTests : IDisposable
{
  private readonly LiturgWebApplicationFactory _factory;
  private readonly HttpClient _client;

  /// <summary>
  /// Inicializa o teste com o host configurado contra o SQL Server de integração.
  /// </summary>
  public SubscriptionsHostSmokeTests(SqlServerFixture sql)
  {
    _factory = new LiturgWebApplicationFactory(sql);
    _client = _factory.CreateClient();
  }

  /// <inheritdoc />
  public void Dispose() => _factory.Dispose();

  /// <summary>
  /// Garante que o host com o módulo Subscriptions registrado responde 200 OK em /health.
  /// </summary>
  [Fact]
  public async Task Host_with_Subscriptions_module_responds_healthy()
  {
    var response = await _client.GetAsync("/health");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
  }
}
