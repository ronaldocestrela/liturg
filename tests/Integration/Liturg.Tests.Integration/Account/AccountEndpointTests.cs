using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Liturg.Modules.Account.Domain;
using Liturg.Tests.Integration.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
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

    // Persiste e sincroniza atividade DESAFIO_BIBLIA de forma idempotente pelo mesmo Guid determinístico.
    var bibleActivityId = Guid.NewGuid();
    var biblePost = await clientA.PostAsJsonAsync(
      "/conta/atividades",
      new
      {
        Version = 1L,
        Entries = new[]
        {
          new
          {
            Id = bibleActivityId,
            ActivityKind = "DESAFIO_BIBLIA",
            ReferenceDate = "2026-12-29",
            ReferenceId = "biblia:11111111-1111-1111-1111-111111111111:dia-12",
            Title = "Desafio da Bíblia — Dia 12 (Gn 37–40)",
            CompletedAtUtc = new DateTimeOffset(2026, 12, 29, 15, 0, 0, TimeSpan.Zero)
          }
        }
      });
    biblePost.EnsureSuccessStatusCode();
    var savedBible = await biblePost.Content.ReadFromJsonAsync<DevotionalActivitiesDto>();
    Assert.NotNull(savedBible);
    Assert.Equal(2, savedBible!.Version);
    Assert.Single(savedBible.Entries, e => e.Id == bibleActivityId && e.ActivityKind == "DESAFIO_BIBLIA");

    var bibleReadB = await clientB.GetAsync("/conta/atividades");
    bibleReadB.EnsureSuccessStatusCode();
    var syncedBible = await bibleReadB.Content.ReadFromJsonAsync<DevotionalActivitiesDto>();
    Assert.NotNull(syncedBible);
    Assert.Single(syncedBible!.Entries, e => e.Id == bibleActivityId && e.ActivityKind == "DESAFIO_BIBLIA");
  }

  /// <summary>
  /// Garante que contas suspensas recebem 403 Forbidden (ProblemDetails) em login, refresh e requisições autenticadas,
  /// e que a revogação global remove todos os refresh tokens do usuário (ADR-0043).
  /// </summary>
  [Fact]
  public async Task Conta_suspensa_retorna_403_no_login_refresh_e_rotas_autenticadas_e_revoga_todos_refresh_tokens()
  {
    await using var factory = new LiturgWebApplicationFactory(sql);
    var client = factory.CreateClient();

    var email = $"suspensa-{Guid.NewGuid():N}@liturg.test";
    var register = await client.PostAsJsonAsync(
      "/conta/cadastro",
      new { Email = email, Password = "senha1234", DisplayName = "Suspensa" });
    register.EnsureSuccessStatusCode();
    var session1 = await register.Content.ReadFromJsonAsync<SessionDto>();
    Assert.NotNull(session1);

    // Emite segundo refresh token para validar revogação global.
    var login2 = await client.PostAsJsonAsync(
      "/conta/entrar",
      new { Email = email, Password = "senha1234" });
    login2.EnsureSuccessStatusCode();
    var session2 = await login2.Content.ReadFromJsonAsync<SessionDto>();
    Assert.NotNull(session2);

    // Suspende a conta via repositório do módulo Account.
    await using (var scope = factory.Services.CreateAsyncScope())
    {
      var repo = scope.ServiceProvider.GetRequiredService<IAccountRepository>();
      var user = await repo.FindByEmailAsync(email, CancellationToken.None);
      Assert.NotNull(user);
      Assert.NotNull(user!.LastLoginAtUtc);

      var suspended = user.Suspend("Suspensão de teste de integração", DateTimeOffset.UtcNow);
      Assert.True(suspended.IsSuccess);
      await repo.UpdateUserAsync(suspended.Value, CancellationToken.None);
    }

    // 1. Requisição autenticada com JWT ainda válido deve retornar 403 Forbidden em ProblemDetails.
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session1!.AccessToken);
    var authed = await client.GetAsync("/conta/preferencias");
    Assert.Equal(HttpStatusCode.Forbidden, authed.StatusCode);
    Assert.Equal("application/problem+json", authed.Content.Headers.ContentType?.MediaType);
    using (var doc = JsonDocument.Parse(await authed.Content.ReadAsStringAsync()))
    {
      Assert.Equal("account.suspended", doc.RootElement.GetProperty("code").GetString());
    }

    // 2. Login por senha deve retornar 403 Forbidden.
    client.DefaultRequestHeaders.Authorization = null;
    var blockedLogin = await client.PostAsJsonAsync(
      "/conta/entrar",
      new { Email = email, Password = "senha1234" });
    Assert.Equal(HttpStatusCode.Forbidden, blockedLogin.StatusCode);
    using (var doc = JsonDocument.Parse(await blockedLogin.Content.ReadAsStringAsync()))
    {
      Assert.Equal("account.suspended", doc.RootElement.GetProperty("code").GetString());
    }

    // 3. Refresh token deve retornar 403 Forbidden e revogar globalmente o segundo refresh token.
    var blockedRefresh = await client.PostAsJsonAsync(
      "/conta/atualizar-token",
      new { RefreshToken = session1.RefreshToken });
    Assert.Equal(HttpStatusCode.Forbidden, blockedRefresh.StatusCode);

    // 4. Segundo refresh token não é mais válido (400 BadRequest: account.invalid_refresh).
    var secondRefresh = await client.PostAsJsonAsync(
      "/conta/atualizar-token",
      new { RefreshToken = session2!.RefreshToken });
    Assert.Equal(HttpStatusCode.BadRequest, secondRefresh.StatusCode);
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