using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Liturg.Tests.Integration.Infrastructure;
using Xunit;

namespace Liturg.Tests.Integration.Account;

/// <summary>
/// Contratos HTTP de conta e sincronização.
/// </summary>
[Collection(nameof(SqlIntegrationCollection))]
public sealed class AccountEndpointTests(SqlServerFixture sql)
{
  /// <summary>
  /// Dois clientes na mesma conta veem favoritos após sincronizar.
  /// </summary>
  [Fact]
  public async Task Favoritos_convergem_para_mesma_conta()
  {
    await using var factory = new LiturgWebApplicationFactory(sql);
    var clientA = factory.CreateClient();
    var clientB = factory.CreateClient();

    var register = await clientA.PostAsJsonAsync(
      "/conta/cadastro",
      new { Email = "sync@liturg.test", Password = "senha1234", DisplayName = "Sync" });
    register.EnsureSuccessStatusCode();
    var session = await register.Content.ReadFromJsonAsync<SessionDto>();
    Assert.NotNull(session);

    clientA.DefaultRequestHeaders.Authorization =
      new AuthenticationHeaderValue("Bearer", session!.AccessToken);

    var put = await clientA.PutAsJsonAsync(
      "/conta/favoritos",
      new { Version = 0L, PrayerIds = new[] { "pai_nosso" } });
    put.EnsureSuccessStatusCode();
    var favorites = await put.Content.ReadFromJsonAsync<FavoritesDto>();
    Assert.NotNull(favorites);
    Assert.Equal(1, favorites!.Version);

    clientB.DefaultRequestHeaders.Authorization =
      new AuthenticationHeaderValue("Bearer", session.AccessToken);

    var getB = await clientB.GetAsync("/conta/favoritos");
    getB.EnsureSuccessStatusCode();
    var read = await getB.Content.ReadFromJsonAsync<FavoritesDto>();
    Assert.Contains("pai_nosso", read!.PrayerIds);
  }

  /// <summary>
  /// Versão antiga devolve 422 com servidor e cliente.
  /// </summary>
  [Fact]
  public async Task Favoritos_conflito_quando_versao_atrasada()
  {
    await using var factory = new LiturgWebApplicationFactory(sql);
    var client = factory.CreateClient();

    var register = await client.PostAsJsonAsync(
      "/conta/cadastro",
      new { Email = "conflict@liturg.test", Password = "senha1234", DisplayName = "Conflito" });
    register.EnsureSuccessStatusCode();
    var session = await register.Content.ReadFromJsonAsync<SessionDto>();
    client.DefaultRequestHeaders.Authorization =
      new AuthenticationHeaderValue("Bearer", session!.AccessToken);

    await client.PutAsJsonAsync("/conta/favoritos", new { Version = 0L, PrayerIds = new[] { "salve_rainha" } });

    var conflict = await client.PutAsJsonAsync(
      "/conta/favoritos",
      new { Version = 0L, PrayerIds = new[] { "pai_nosso" } });
    Assert.Equal(HttpStatusCode.UnprocessableEntity, conflict.StatusCode);
    var body = await conflict.Content.ReadAsStringAsync();
    Assert.Contains("servidor", body, StringComparison.OrdinalIgnoreCase);
    Assert.Contains("cliente", body, StringComparison.OrdinalIgnoreCase);
  }

  /// <summary>
  /// Entrada social de teste associa por e-mail.
  /// </summary>
  [Fact]
  public async Task Entrada_social_vincula_email_existente()
  {
    await using var factory = new LiturgWebApplicationFactory(sql);
    var client = factory.CreateClient();

    await client.PostAsJsonAsync(
      "/conta/cadastro",
      new { Email = "social@liturg.test", Password = "senha1234", DisplayName = "Social" });

    var social = await client.PostAsJsonAsync(
      "/conta/entrar/google",
      new { IdToken = "test:social@liturg.test|Social Google|google-subject-1" });
    social.EnsureSuccessStatusCode();
    var session = await social.Content.ReadFromJsonAsync<SessionDto>();
    Assert.Equal("social@liturg.test", session!.Email);
  }

  /// <summary>
  /// Entrada social aceita Microsoft e Apple além de Google.
  /// </summary>
  [Theory]
  [InlineData("microsoft", "ms@liturg.test", "Devoto Microsoft", "ms-subject-1")]
  [InlineData("apple", "apple@liturg.test", "Devoto Apple", "apple-subject-1")]
  public async Task Entrada_social_suporta_microsoft_e_apple(
    string provedor,
    string email,
    string nome,
    string subject)
  {
    await using var factory = new LiturgWebApplicationFactory(sql);
    var client = factory.CreateClient();

    var social = await client.PostAsJsonAsync(
      $"/conta/entrar/{provedor}",
      new { IdToken = $"test:{email}|{nome}|{subject}" });
    social.EnsureSuccessStatusCode();
    var session = await social.Content.ReadFromJsonAsync<SessionDto>();
    Assert.Equal(email, session!.Email);
    Assert.Equal(nome, session.DisplayName);
  }

  /// <summary>
  /// Listagem de provedores retorna Google, Microsoft e Apple sem expor segredos.
  /// </summary>
  [Fact]
  public async Task Provedores_sociais_expoe_disponibilidade_sem_vazar_segredos()
  {
    await using var factory = new LiturgWebApplicationFactory(sql);
    var client = factory.CreateClient();

    var response = await client.GetAsync("/conta/provedores");
    response.EnsureSuccessStatusCode();
    var raw = await response.Content.ReadAsStringAsync();
    Assert.DoesNotContain("clientSecret", raw, StringComparison.OrdinalIgnoreCase);

    var payload = await response.Content.ReadFromJsonAsync<ExternalProvidersDto>();
    Assert.NotNull(payload);
    Assert.Equal(3, payload!.Providers.Length);
    Assert.Contains(payload.Providers, p => p.Provider == "google");
    Assert.Contains(payload.Providers, p => p.Provider == "microsoft");
    Assert.Contains(payload.Providers, p => p.Provider == "apple");
  }

  /// <summary>
  /// Provedores só retornam habilitados quando Enabled=true e ClientId está configurado.
  /// </summary>
  [Fact]
  public async Task Provedores_sociais_marca_enabled_somente_quando_habilitado_com_client_id()
  {
    var overrides = new Dictionary<string, string?>
    {
      ["Account:External:Google:Enabled"] = "true",
      ["Account:External:Google:ClientId"] = "google-pub-id",
      ["Account:External:Google:ClientSecret"] = "segredo-nao-exposto",
      ["Account:External:Microsoft:Enabled"] = "false",
      ["Account:External:Microsoft:ClientId"] = "ms-pub-id",
      ["Account:External:Apple:Enabled"] = "true",
      ["Account:External:Apple:ClientId"] = ""
    };

    await using var factory = new LiturgWebApplicationFactory(sql, settingsOverrides: overrides);
    var client = factory.CreateClient();

    var response = await client.GetAsync("/conta/provedores");
    response.EnsureSuccessStatusCode();
    var raw = await response.Content.ReadAsStringAsync();
    Assert.DoesNotContain("segredo-nao-exposto", raw, StringComparison.Ordinal);

    var payload = await response.Content.ReadFromJsonAsync<ExternalProvidersDto>();
    Assert.NotNull(payload);

    var google = Assert.Single(payload!.Providers, p => p.Provider == "google");
    var microsoft = Assert.Single(payload.Providers, p => p.Provider == "microsoft");
    var apple = Assert.Single(payload.Providers, p => p.Provider == "apple");

    Assert.True(google.Enabled);
    Assert.Equal("google-pub-id", google.ClientId);
    Assert.False(microsoft.Enabled);
    Assert.Null(microsoft.ClientId);
    Assert.False(apple.Enabled);
    Assert.Null(apple.ClientId);
  }

  /// <summary>
  /// Atividades devocionais (leitura diária e oração feita) convergem entre clientes e detectam conflito de versão.
  /// </summary>
  [Fact]
  public async Task Atividades_devocionais_convergem_e_retornam_conflito_em_versao_atrasada()
  {
    await using var factory = new LiturgWebApplicationFactory(sql);
    var clientA = factory.CreateClient();
    var clientB = factory.CreateClient();

    var unauth = await clientA.GetAsync("/conta/atividades");
    Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

    var register = await clientA.PostAsJsonAsync(
      "/conta/cadastro",
      new { Email = "calendario@liturg.test", Password = "senha1234", DisplayName = "Calendário" });
    register.EnsureSuccessStatusCode();
    var session = await register.Content.ReadFromJsonAsync<SessionDto>();
    Assert.NotNull(session);

    clientA.DefaultRequestHeaders.Authorization =
      new AuthenticationHeaderValue("Bearer", session!.AccessToken);
    clientB.DefaultRequestHeaders.Authorization =
      new AuthenticationHeaderValue("Bearer", session.AccessToken);

    var activityId = Guid.NewGuid();
    var post = await clientA.PostAsJsonAsync(
      "/conta/atividades",
      new
      {
        Version = 0L,
        Entries = new[]
        {
          new
          {
            Id = activityId,
            ActivityKind = "LEITURA_DIARIA",
            ReferenceDate = "2026-12-07",
            ReferenceId = (string?)null,
            Title = "Segunda-feira da 2ª Semana do Advento",
            CompletedAtUtc = new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero)
          }
        }
      });
    post.EnsureSuccessStatusCode();
    var saved = await post.Content.ReadFromJsonAsync<DevotionalActivitiesDto>();
    Assert.NotNull(saved);
    Assert.Equal(1, saved!.Version);
    Assert.Single(saved.Entries, e => e.Id == activityId);

    var readB = await clientB.GetAsync("/conta/atividades");
    readB.EnsureSuccessStatusCode();
    var synced = await readB.Content.ReadFromJsonAsync<DevotionalActivitiesDto>();
    Assert.NotNull(synced);
    Assert.Equal(1, synced!.Version);
    Assert.Single(synced.Entries, e => e.Id == activityId);

    var conflict = await clientB.PostAsJsonAsync(
      "/conta/atividades",
      new
      {
        Version = 0L,
        Entries = new[]
        {
          new
          {
            Id = Guid.NewGuid(),
            ActivityKind = "ORACAO",
            ReferenceDate = "2026-12-07",
            ReferenceId = "pai_nosso",
            Title = "Pai Nosso",
            CompletedAtUtc = new DateTimeOffset(2026, 12, 7, 11, 0, 0, TimeSpan.Zero)
          }
        }
      });
    Assert.Equal(HttpStatusCode.UnprocessableEntity, conflict.StatusCode);
  }

  private sealed record SessionDto(
    string AccessToken,
    string RefreshToken,
    int ExpiresInSeconds,
    string Email,
    string DisplayName);

  private sealed record FavoritesDto(long Version, string[] PrayerIds);

  private sealed record ExternalProviderDto(string Provider, bool Enabled, string? ClientId);

  private sealed record ExternalProvidersDto(ExternalProviderDto[] Providers);

  private sealed record DevotionalActivityEntryDto(
    Guid Id,
    string ActivityKind,
    DateOnly ReferenceDate,
    string? ReferenceId,
    string Title,
    DateTimeOffset CompletedAtUtc);

  private sealed record DevotionalActivitiesDto(long Version, DevotionalActivityEntryDto[] Entries);
}