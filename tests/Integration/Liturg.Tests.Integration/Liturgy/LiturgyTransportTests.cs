using System.Net;
using System.Net.Http.Headers;
using Liturg.Modules.Liturgy.Application;
using Liturg.Modules.Liturgy.Domain;
using Liturg.SharedKernel;
using Liturg.Tests.Integration.Infrastructure;

namespace Liturg.Tests.Integration.Liturgy;

/// <summary>
/// Compressão e Cache-Control do GET de liturgia (ADR-0022).
/// </summary>
[Collection(nameof(SqlIntegrationCollection))]
public sealed class LiturgyTransportTests : IDisposable
{
  private readonly LiturgWebApplicationFactory _factory;
  private readonly HttpClient _client;

  public LiturgyTransportTests(SqlServerFixture sql)
  {
    _factory = new LiturgWebApplicationFactory(sql);
    _client = _factory.CreateClient();
  }

  public void Dispose() => _factory.Dispose();

  [Fact]
  public async Task Ao_vivo_sem_atualizar_expõe_cache_publico_300_segundos()
  {
    _factory.LiveState.Next = Result.Success(LiturgyEndpointTestsData.ValidLive());

    var response = await _client.GetAsync("/liturgia/2026-08-04");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.Equal("public, max-age=300", response.Headers.CacheControl?.ToString());
  }

  [Fact]
  public async Task Ao_vivo_com_atualizar_false_expõe_cache_publico_300_segundos()
  {
    _factory.LiveState.Next = Result.Success(LiturgyEndpointTestsData.ValidLive());

    var response = await _client.GetAsync("/liturgia/2026-08-04?atualizar=false");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.Equal("public, max-age=300", response.Headers.CacheControl?.ToString());
  }

  [Fact]
  public async Task Ao_vivo_com_atualizar_true_usa_no_store()
  {
    _factory.LiveState.Next = Result.Success(LiturgyEndpointTestsData.ValidLive());

    var response = await _client.GetAsync("/liturgia/2026-08-04?atualizar=true");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    var cacheAtualizar = response.Headers.CacheControl?.ToString() ?? string.Empty;
    Assert.DoesNotContain("max-age", cacheAtualizar, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public async Task Catalogo_offline_usa_no_store()
  {
    _factory.LiveState.Next = Result.Failure<LiveLiturgyPayload>(
      new Error("liturgy.network", "falha", ErrorType.ExternalFailure));

    var response = await _client.GetAsync("/liturgia/2026-08-06");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
  }

  [Fact]
  public async Task Parametro_data_invalido_nao_expõe_max_age()
  {
    var response = await _client.GetAsync("/liturgia/2026-02-31");

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    var cache = response.Headers.CacheControl?.ToString() ?? string.Empty;
    Assert.DoesNotContain("max-age", cache, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public async Task Json_ao_vivo_responde_brotli_quando_cliente_pedir_br()
  {
    _factory.LiveState.Next = Result.Success(LiturgyEndpointTestsData.ValidLive());

    using var raw = new HttpClient(_factory.Server.CreateHandler())
    {
      BaseAddress = _factory.Server.BaseAddress
    };
    using var request = new HttpRequestMessage(HttpMethod.Get, "/liturgia/2026-08-04");
    request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("br"));

    var response = await raw.SendAsync(request);

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.Equal("br", response.Content.Headers.ContentEncoding.FirstOrDefault());
  }
}