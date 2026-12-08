using System.Net;
using Liturg.Tests.Integration.Infrastructure;

namespace Liturg.Tests.Integration.Assistant;

/// <summary>
/// Valida que o host inicializa com o módulo Assistant composto e gera a especificação OpenAPI sem erros.
/// </summary>
[Collection(nameof(SqlIntegrationCollection))]
public sealed class AssistantHostSmokeTests : IDisposable
{
  private readonly LiturgWebApplicationFactory _factory;
  private readonly HttpClient _client;

  /// <summary>
  /// Inicializa o teste com o host configurado contra o SQL Server de integração.
  /// </summary>
  public AssistantHostSmokeTests(SqlServerFixture sql)
  {
    _factory = new LiturgWebApplicationFactory(sql);
    _client = _factory.CreateClient();
  }

  /// <inheritdoc />
  public void Dispose() => _factory.Dispose();

  /// <summary>
  /// Garante que o host com o módulo Assistant registrado expõe a especificação OpenAPI v1 com sucesso.
  /// </summary>
  [Fact]
  public async Task Host_with_Assistant_module_exposes_openapi_document()
  {
    var response = await _client.GetAsync("/openapi/v1.json");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
  }
}
