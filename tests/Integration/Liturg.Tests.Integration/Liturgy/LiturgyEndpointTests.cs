using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Liturg.Modules.Liturgy.Application;
using Liturg.Modules.Liturgy.Domain;
using Liturg.SharedKernel;
using Liturg.Tests.Integration.Infrastructure;

namespace Liturg.Tests.Integration.Liturgy;

[Collection(nameof(SqlIntegrationCollection))]
public sealed class LiturgyEndpointTests : IDisposable
{
  private readonly LiturgWebApplicationFactory _factory;
  private readonly HttpClient _client;

  public LiturgyEndpointTests(SqlServerFixture sql)
  {
    _factory = new LiturgWebApplicationFactory(sql);
    _client = _factory.CreateClient();
  }

  public void Dispose() => _factory.Dispose();

  [Fact]
  public async Task Resposta_ao_vivo_retorna_200_com_origem_AoVivo()
  {
    _factory.LiveState.Next = Result.Success(LiturgyEndpointTestsData.ValidLive());

    var response = await _client.GetAsync("/liturgia/2026-08-04");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var json = await response.Content.ReadFromJsonAsync<JsonElement>();
    Assert.Equal("AoVivo", json.GetProperty("origin").GetString());
    Assert.Equal("Evangelho integração", json.GetProperty("gospel").GetProperty("text").GetString());
  }

  [Fact]
  public async Task Falha_externa_retorna_catálogo_com_origem_offline()
  {
    _factory.LiveState.Next = Result.Failure<LiveLiturgyPayload>(
      new Error("liturgy.network", "falha", ErrorType.ExternalFailure));

    var response = await _client.GetAsync("/liturgia/2026-08-06?atualizar=true");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var json = await response.Content.ReadFromJsonAsync<JsonElement>();
    Assert.Equal("CatalogoOffline", json.GetProperty("origin").GetString());
    Assert.Equal("Mt 7, 21.24-27", json.GetProperty("gospel").GetProperty("reference").GetString());
  }

  [Theory]
  [InlineData("/liturgia/2026-02-31")]
  [InlineData("/liturgia/01-12-2026")]
  [InlineData("/liturgia/2026-06-15?atualizar=sim")]
  public async Task Parametros_invalidos_retornam_400(string url)
  {
    var response = await _client.GetAsync(url);
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }
}

internal static class LiturgyEndpointTestsData
{
  internal static LiveLiturgyPayload ValidLive() => new(
    "Celebração teste",
    "verde",
    new LiveLiturgyReading("R1", "T1", "Primeira"),
    new LiveLiturgyPsalm("S", "Ref", "Salmo"),
    null,
    new LiveLiturgyReading("Ev", "Ev", "Evangelho integração"),
    new LiveLiturgyMassPrayers("E", "C", "O", "CA", "P"));
}