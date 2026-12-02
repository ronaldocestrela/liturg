using System.Net;
using System.Text.Json;
using Liturg.Tests.Integration.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Liturg.Tests.Integration.Hosting;

[Collection(nameof(SqlIntegrationCollection))]
public sealed class RateLimitEndpointTests(SqlServerFixture sql)
{
  [Fact]
  public async Task Terceira_requisição_acima_do_limite_retorna_429_com_ProblemDetails()
  {
    using var factory = new LiturgWebApplicationFactory(sql, permitLimitOverride: 2);
    using var client = factory.CreateClient();

    _ = await client.GetAsync("/tercos/misterios/2026-06-19");
    _ = await client.GetAsync("/tercos/misterios/2026-06-19");

    var third = await client.GetAsync("/tercos/misterios/2026-06-19");

    Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);

    var json = JsonDocument.Parse(await third.Content.ReadAsStringAsync());
    Assert.Equal(429, json.RootElement.GetProperty("status").GetInt32());
    Assert.Equal("RateLimit", json.RootElement.GetProperty("errorType").GetString());
  }
}