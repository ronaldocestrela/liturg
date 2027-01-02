using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Liturg.Modules.Account.Domain;
using Liturg.Modules.Audio.Api;
using Liturg.Modules.Audio.Infrastructure.Persistence;
using Liturg.Modules.Backoffice.Api;
using Liturg.Modules.Liturgy.Application;
using Liturg.Modules.Liturgy.Infrastructure.Persistence;
using Liturg.SharedKernel;
using Liturg.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Tests.Integration.Audio;

/// <summary>
/// Testes de integração HTTP ponta a ponta dos endpoints administrativos de Áudio TTS
/// (<c>/api/v1/backoffice/audio/*</c>) com SQL Server via Testcontainers (Fase 5).
/// </summary>
[Collection(nameof(SqlIntegrationCollection))]
public sealed class AudioBackofficeEndpointsTests(SqlServerFixture sql)
{
  /// <summary>
  /// Garante isolamento de autenticação (401 sem token ou com JWT público) e RBAC
  /// (Analyst lê métricas e recebe 403 em mutações; Support executa prewarm e re-geração).
  /// </summary>
  [Fact]
  public async Task Backoffice_audio_endpoints_enforce_auth_rbac_and_execute_prewarm_and_regenerate()
  {
    await using var factory = new LiturgWebApplicationFactory(sql);
    using var client = factory.CreateClient();

    await CleanAudioTablesAsync(factory.Services);
    await ClearLiturgyDayCacheAsync(factory.Services, "2026-12-30");
    factory.LiveState.Next = Result.Success(new LiveLiturgyPayload(
      CelebrationTitle: "Sexto Dia na Oitava do Natal",
      RawColor: "branco",
      FirstReading: new LiveLiturgyReading("1Jo 2,12-17", "Primeira Leitura", "Filhinhos, eu vos escrevo porque os vossos pecados foram perdoados."),
      Psalm: new LiveLiturgyPsalm("Sl 95(96)", "Alegre-se o céu e exulte a terra.", "Cantai ao Senhor um canto novo, cantai ao Senhor, terra inteira."),
      SecondReading: null,
      Gospel: new LiveLiturgyReading("Lc 2,36-40", "Evangelho", "Naquele tempo, havia uma profetisa chamada Ana, filha de Fanuel."),
      Prayers: null));

    // 1. Sem token -> 401
    var anonMetrics = await client.GetAsync("/api/v1/backoffice/audio/metricas");
    Assert.Equal(HttpStatusCode.Unauthorized, anonMetrics.StatusCode);

    // 2. JWT público (liturg-clients) -> 401 (esquema BackofficeBearer rejeita audiência pública)
    var userEmail = $"public-{Guid.NewGuid():N}@liturg.test";
    var regResp = await client.PostAsJsonAsync(
      "/conta/cadastro",
      new { email = userEmail, password = "SenhaForte123", displayName = "Fiel" });
    regResp.EnsureSuccessStatusCode();
    var publicSession = await regResp.Content.ReadFromJsonAsync<JsonElement>();
    var publicToken = publicSession.GetProperty("accessToken").GetString()!;

    using (var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/backoffice/audio/metricas"))
    {
      req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", publicToken);
      var resp = await client.SendAsync(req);
      Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    // 3. Operador Analyst -> 200 em GET /metricas (com Cache-Control: no-store), 403 em POST /prewarm-liturgia e /regerar
    var analystToken = await SeedAndLoginOperatorAsync(factory, client, AccountRole.Analyst);

    using (var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/backoffice/audio/metricas"))
    {
      req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", analystToken);
      var resp = await client.SendAsync(req);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
      Assert.Contains("no-store", resp.Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);

      var metrics = await resp.Content.ReadFromJsonAsync<AudioBackofficeMetricsResponse>();
      Assert.NotNull(metrics);
      Assert.Equal(0, metrics!.LiturgyReadyTracks);
    }

    using (var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/backoffice/audio/prewarm-liturgia"))
    {
      req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", analystToken);
      req.Content = JsonContent.Create(new PrewarmLiturgyAudioRequest("2026-12-30"));
      var resp = await client.SendAsync(req);
      Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    using (var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/backoffice/audio/regerar"))
    {
      req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", analystToken);
      req.Content = JsonContent.Create(new RegenerateAudioTrackRequest("liturgy:2026-12-30:gospel"));
      var resp = await client.SendAsync(req);
      Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    // 4. Operador Support -> 200 em POST /prewarm-liturgia e POST /regerar, refletindo nas métricas
    var supportToken = await SeedAndLoginOperatorAsync(factory, client, AccountRole.Support);

    using (var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/backoffice/audio/prewarm-liturgia"))
    {
      req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", supportToken);
      req.Content = JsonContent.Create(new PrewarmLiturgyAudioRequest("2026-12-30"));
      var resp = await client.SendAsync(req);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
      Assert.Contains("no-store", resp.Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);

      var report = await resp.Content.ReadFromJsonAsync<AudioPrewarmReportResponse>();
      Assert.NotNull(report);
      Assert.Equal("2026-12-30", report!.DateKey);
      Assert.True(report.TotalItems >= 3);
      Assert.Equal(0, report.FailedCount);
    }

    using (var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/backoffice/audio/regerar"))
    {
      req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", supportToken);
      req.Content = JsonContent.Create(new RegenerateAudioTrackRequest("liturgy:2026-12-30:gospel", ForceRefreshLiturgy: false));
      var resp = await client.SendAsync(req);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

      var track = await resp.Content.ReadFromJsonAsync<AudioTrackResponse>();
      Assert.NotNull(track);
      Assert.Equal("liturgy:2026-12-30:gospel", track!.ResourceKey);
      Assert.False(track.CacheHit);
    }

    // 5. Confirma métricas atualizadas e presença dos endpoints no documento OpenAPI
    using (var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/backoffice/audio/metricas"))
    {
      req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", supportToken);
      var resp = await client.SendAsync(req);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

      var metrics = await resp.Content.ReadFromJsonAsync<AudioBackofficeMetricsResponse>();
      Assert.NotNull(metrics);
      Assert.True(metrics!.LiturgyReadyTracks >= 3);
      Assert.True(metrics.MonthlySynthesizedCharacters > 0);
    }

    var openApiResp = await client.GetAsync("/openapi/v1.json");
    Assert.Equal(HttpStatusCode.OK, openApiResp.StatusCode);
    var openApiJson = await openApiResp.Content.ReadAsStringAsync();
    Assert.Contains("/api/v1/backoffice/audio/metricas", openApiJson, StringComparison.Ordinal);
    Assert.Contains("/api/v1/backoffice/audio/regerar", openApiJson, StringComparison.Ordinal);
    Assert.Contains("/api/v1/backoffice/audio/prewarm-liturgia", openApiJson, StringComparison.Ordinal);
  }

  private static async Task<string> SeedAndLoginOperatorAsync(
    LiturgWebApplicationFactory factory,
    HttpClient client,
    AccountRole role)
  {
    var email = $"audio-op-{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@liturg.test";
    const string password = "SenhaForte123";

    await using (var scope = factory.Services.CreateAsyncScope())
    {
      var repo = scope.ServiceProvider.GetRequiredService<IAccountRepository>();
      var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
      var created = await repo.CreateUserAsync(email, $"Operador {role}", hasher.Hash(password), CancellationToken.None);
      await repo.UpdateUserAsync(created.WithRole(role), CancellationToken.None);
    }

    var login = await client.PostAsJsonAsync("/api/v1/admin/auth/login", new BackofficeLoginRequest(email, password));
    login.EnsureSuccessStatusCode();
    var session = await login.Content.ReadFromJsonAsync<BackofficeSessionContract>();
    return session!.AccessToken;
  }

  private static async Task CleanAudioTablesAsync(IServiceProvider services)
  {
    await using var scope = services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<AudioDbContext>();
    await db.TtsUsageEvents.ExecuteDeleteAsync();
    await db.AudioTracks.ExecuteDeleteAsync();
  }

  private static async Task ClearLiturgyDayCacheAsync(IServiceProvider services, string dateKey)
  {
    await using var scope = services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<LiturgyDbContext>();
    await db.DayCache.Where(e => e.DateKey == dateKey).ExecuteDeleteAsync();
  }
}
