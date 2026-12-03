using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Liturg.Tests.Integration.Infrastructure;

namespace Liturg.Tests.Integration.Account;

/// <summary>
/// Cache-Control nas rotas de conta (ADR-0022).
/// </summary>
[Collection(nameof(SqlIntegrationCollection))]
public sealed class AccountTransportTests(SqlServerFixture sql)
{
  [Fact]
  public async Task Cadastro_responde_no_store()
  {
    await using var factory = new LiturgWebApplicationFactory(sql);
    using var client = factory.CreateClient();

    var response = await client.PostAsJsonAsync(
      "/conta/cadastro",
      new { Email = "cache@liturg.test", Password = "senha1234", DisplayName = "Cache" });

    response.EnsureSuccessStatusCode();
    Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
  }

  [Fact]
  public async Task Favoritos_autenticado_responde_no_store()
  {
    await using var factory = new LiturgWebApplicationFactory(sql);
    using var client = factory.CreateClient();

    var register = await client.PostAsJsonAsync(
      "/conta/cadastro",
      new { Email = "fav-cache@liturg.test", Password = "senha1234", DisplayName = "Fav" });
    register.EnsureSuccessStatusCode();
    var session = await register.Content.ReadFromJsonAsync<SessionDto>();
    Assert.NotNull(session);

    client.DefaultRequestHeaders.Authorization =
      new AuthenticationHeaderValue("Bearer", session!.AccessToken);

    var response = await client.GetAsync("/conta/favoritos");

    response.EnsureSuccessStatusCode();
    Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
  }

  private sealed record SessionDto(
    string AccessToken,
    string RefreshToken,
    int ExpiresInSeconds,
    string Email,
    string DisplayName);
}