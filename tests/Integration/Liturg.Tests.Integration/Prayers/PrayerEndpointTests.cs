using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Liturg.Tests.Integration.Infrastructure;

namespace Liturg.Tests.Integration.Prayers;

[Collection(nameof(SqlIntegrationCollection))]
public sealed class PrayerEndpointTests : IDisposable
{
  private readonly LiturgWebApplicationFactory _factory;
  private readonly HttpClient _client;

  public PrayerEndpointTests(SqlServerFixture sql)
  {
    _factory = new LiturgWebApplicationFactory(sql);
    _client = _factory.CreateClient();
  }

  public void Dispose() => _factory.Dispose();

  [Fact]
  public async Task Lista_sem_filtro_contém_dezesseis_ids_e_cinco_categorias()
  {
    var response = await _client.GetAsync("/oracoes");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);

    var json = await response.Content.ReadFromJsonAsync<JsonElement>();
    var items = json.GetProperty("items").EnumerateArray().ToList();
    Assert.Equal(16, items.Count);

    var categoryLabels = items
      .Select(i => i.GetProperty("categoryLabel").GetString()!)
      .Distinct()
      .OrderBy(l => l)
      .ToArray();

    Assert.Equal(
      ["Essenciais", "Eucarísticas", "Manhã e Noite", "Marianas", "Santos"],
      categoryLabels);
  }

  [Fact]
  public async Task Busca_Salve_retorna_salve_rainha()
  {
    var response = await _client.GetAsync("/oracoes?busca=Salve");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);

    var json = await response.Content.ReadFromJsonAsync<JsonElement>();
    var items = json.GetProperty("items").EnumerateArray().ToList();
    Assert.Single(items);
    Assert.Equal("salve_rainha", items[0].GetProperty("id").GetString());
  }

  [Fact]
  public async Task Id_inexistente_retorna_404()
  {
    var response = await _client.GetAsync("/oracoes/inexistente");
    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }
}