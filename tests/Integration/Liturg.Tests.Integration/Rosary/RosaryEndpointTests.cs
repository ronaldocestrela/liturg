using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Liturg.Tests.Integration.Infrastructure;

namespace Liturg.Tests.Integration.Rosary;

[Collection(nameof(SqlIntegrationCollection))]
public sealed class RosaryEndpointTests : IDisposable
{
  private readonly LiturgWebApplicationFactory _factory;
  private readonly HttpClient _client;

  public RosaryEndpointTests(SqlServerFixture sql)
  {
    _factory = new LiturgWebApplicationFactory(sql);
    _client = _factory.CreateClient();
  }

  public void Dispose() => _factory.Dispose();

  [Fact]
  public async Task Quinta_feira_retorna_Santo_Terco_Luminosos()
  {
    var response = await _client.GetAsync("/tercos/SANTO_TERCO/roteiro?data=2026-12-03");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var json = await response.Content.ReadFromJsonAsync<JsonElement>();
    Assert.Equal("LUMINOSOS", json.GetProperty("mysterySet").GetProperty("id").GetString());
    Assert.Equal(73, json.GetProperty("steps").GetArrayLength());
    var firstAnnounce = json.GetProperty("steps").EnumerateArray()
      .First(s => s.GetProperty("beadKind").GetString() == "MysteryAnnounce");
    Assert.Equal("O Batismo de Jesus no rio Jordão",
      firstAnnounce.GetProperty("mystery").GetProperty("title").GetString());
  }

  [Theory]
  [InlineData("/tercos/misterios/2026-02-31")]
  [InlineData("/tercos/SANTO_TERCO/roteiro?data=01-12-2026")]
  [InlineData("/tercos/TIPO_INVALIDO/roteiro?data=2026-12-03")]
  [InlineData("/tercos/DIVINA_MISERICORDIA/roteiro?data=2026-12-03&conjunto=GOZOSOS")]
  public async Task Parametros_invalidos_retornam_400(string url)
  {
    var response = await _client.GetAsync(url);
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task Misterios_do_dia_quinta_sao_Luminosos()
  {
    var response = await _client.GetAsync("/tercos/misterios/2026-12-03");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var json = await response.Content.ReadFromJsonAsync<JsonElement>();
    Assert.Equal("LUMINOSOS", json.GetProperty("mysterySet").GetProperty("id").GetString());
    Assert.Equal(5, json.GetProperty("mysteries").GetArrayLength());
  }
}