using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Liturg.Modules.Audio.Api;
using Liturg.Modules.Audio.Application.Commands;
using Liturg.Modules.Audio.Infrastructure.Persistence;
using Liturg.Modules.Bible.Application.Ingestion;
using Liturg.Modules.Bible.Domain;
using Liturg.Modules.Bible.Infrastructure.Persistence;
using Liturg.Modules.Liturgy.Application;
using Liturg.Modules.Liturgy.Infrastructure.Persistence;
using Liturg.Modules.Subscriptions.Api;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;
using Liturg.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Tests.Integration.Audio;

/// <summary>
/// Testes de integração HTTP ponta a ponta dos endpoints do módulo <c>Audio</c> (Fase 2 / ADR-0056):
/// 401/403 por assinatura, amostra gratuita pública, Presigned URLs, deduplicação single-flight,
/// cota diária (429) e circuit breaker mensal (503).
/// </summary>
[Collection(nameof(SqlIntegrationCollection))]
public sealed class AudioEndpointsTests : IDisposable
{
  private readonly SqlServerFixture _sql;
  private readonly LiturgWebApplicationFactory _factory;
  private readonly HttpClient _client;

  /// <summary>
  /// Inicializa o teste com host conectado ao SQL Server 2025 de integração.
  /// </summary>
  public AudioEndpointsTests(SqlServerFixture sql)
  {
    _sql = sql;
    _factory = new LiturgWebApplicationFactory(sql);
    _client = _factory.CreateClient();
  }

  /// <inheritdoc />
  public void Dispose() => _factory.Dispose();

  /// <summary>
  /// Garante 401 Unauthorized sem JWT e 403 Forbidden (subscriptions.inactive) para usuário autenticado sem assinatura ativa
  /// em todas as rotas pagas do módulo Audio.
  /// </summary>
  [Fact]
  public async Task Paid_audio_routes_return_401_without_jwt_and_403_without_active_subscription()
  {
    var routes = new[]
    {
      "/api/v1/audio/liturgia/2026-12-30",
      "/api/v1/audio/biblia/capitulos/1",
      "/api/v1/audio/biblia/dias/1"
    };

    foreach (var route in routes)
    {
      var anon = await _client.GetAsync(route);
      Assert.Equal(HttpStatusCode.Unauthorized, anon.StatusCode);
    }

    var token = await RegisterAndGetAccessTokenAsync(_client);
    _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    foreach (var route in routes)
    {
      var forbidden = await _client.GetAsync(route);
      Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
      Assert.Equal("application/problem+json", forbidden.Content.Headers.ContentType?.MediaType);

      using var doc = JsonDocument.Parse(await forbidden.Content.ReadAsStringAsync());
      Assert.Equal("subscriptions.inactive", doc.RootElement.GetProperty("code").GetString());
    }
  }

  /// <summary>
  /// Garante que GET /api/v1/audio/amostra é público (AllowAnonymous), retorna Cache-Control público e Presigned URL após upload.
  /// </summary>
  [Fact]
  public async Task Free_voice_sample_endpoint_is_public_and_returns_presigned_url_after_upload()
  {
    await using (var scope = _factory.Services.CreateAsyncScope())
    {
      var upload = scope.ServiceProvider.GetRequiredService<UploadFreeVoiceSampleCommand>();
      var uploadResult = await upload.ExecuteAsync([0xFF, 0xFB, 0x50, 0x00, 0xAA, 0xBB, 0xCC, 0xDD]);
      Assert.True(uploadResult.IsSuccess);
    }

    var response = await _client.GetAsync("/api/v1/audio/amostra");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.Contains("public", response.Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    Assert.Contains("max-age=3600", response.Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);

    var sample = await response.Content.ReadFromJsonAsync<FreeVoiceSampleResponse>();
    Assert.NotNull(sample);
    Assert.Contains("https://media.liturg.test/liturg-audio/samples/default/", sample!.AudioUrl);
  }

  /// <summary>
  /// Garante que assinante ativo obtém playlist da Liturgia da Palavra com Presigned URLs, Cache-Control: no-store
  /// e reaproveitamento integral em cache na segunda chamada.
  /// </summary>
  [Fact]
  public async Task Active_subscriber_gets_liturgy_word_playlist_and_second_call_is_cached()
  {
    await CleanAudioTablesAsync(_factory.Services);
    await ClearLiturgyDayCacheAsync(_factory.Services, "2026-12-30");
    _factory.LiveState.Next = Result.Success(CreateSampleLiveLiturgy());

    var token = await RegisterActiveSubscriberAsync(_client, _factory);
    _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    var firstResponse = await _client.GetAsync("/api/v1/audio/liturgia/2026-12-30");
    Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
    Assert.Contains("no-store", firstResponse.Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);

    var firstPlaylist = await firstResponse.Content.ReadFromJsonAsync<LiturgyWordAudioPlaylistResponse>();
    Assert.NotNull(firstPlaylist);
    Assert.Equal("2026-12-30", firstPlaylist!.DateKey);
    Assert.True(firstPlaylist.Tracks.Count is 3 or 4);
    Assert.All(firstPlaylist.Tracks, t =>
    {
      Assert.StartsWith("https://media.liturg.test/liturg-audio/", t.AudioUrl);
      Assert.False(t.CacheHit);
    });

    var callsAfterFirst = _factory.AudioTtsState.CallCount;
    Assert.Equal(firstPlaylist.Tracks.Count, callsAfterFirst);

    var secondResponse = await _client.GetAsync("/api/v1/audio/liturgia/2026-12-30");
    Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);
    var secondPlaylist = await secondResponse.Content.ReadFromJsonAsync<LiturgyWordAudioPlaylistResponse>();
    Assert.NotNull(secondPlaylist);
    Assert.All(secondPlaylist!.Tracks, t => Assert.True(t.CacheHit));
    Assert.Equal(callsAfterFirst, _factory.AudioTtsState.CallCount);
  }

  /// <summary>
  /// Garante deduplicação single-flight sob requisições concorrentes simultâneas para o mesmo capítulo bíblico.
  /// </summary>
  [Fact]
  public async Task Concurrent_requests_for_same_bible_chapter_synthesize_only_once()
  {
    await CleanAudioTablesAsync(_factory.Services);
    await SeedMinimalBibleChaptersAsync(_factory.Services);

    var token = await RegisterActiveSubscriberAsync(_client, _factory);
    _factory.AudioTtsState.ArtificialDelay = TimeSpan.FromMilliseconds(250);

    var requests = Enumerable.Range(0, 4).Select(async _ =>
    {
      using var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/audio/biblia/capitulos/1");
      req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
      return await _client.SendAsync(req);
    });

    var responses = await Task.WhenAll(requests);
    Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
    Assert.Equal(1, _factory.AudioTtsState.CallCount);
  }

  /// <summary>
  /// Garante 429 Too Many Requests ao exceder cota diária por usuário em cache miss e 503 Service Unavailable no circuit breaker mensal.
  /// </summary>
  [Fact]
  public async Task Cost_guardrails_return_429_for_user_quota_and_503_for_monthly_budget()
  {
    await CleanAudioTablesAsync(_factory.Services);
    await SeedMinimalBibleChaptersAsync(_factory.Services);

    // 1. Testa cota diária por usuário = 1.
    using (var quotaFactory = new LiturgWebApplicationFactory(
      _sql,
      settingsOverrides: new Dictionary<string, string?>
      {
        ["Audio:Limits:MaxOnDemandGenerationsPerUserPerDay"] = "1",
        ["Audio:Limits:MonthlyCharacterBudget"] = "500000"
      }))
    {
      var quotaClient = quotaFactory.CreateClient();
      var token = await RegisterActiveSubscriberAsync(quotaClient, quotaFactory);
      quotaClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

      var ch1 = await quotaClient.GetAsync("/api/v1/audio/biblia/capitulos/1");
      Assert.Equal(HttpStatusCode.OK, ch1.StatusCode);

      var ch2Blocked = await quotaClient.GetAsync("/api/v1/audio/biblia/capitulos/2");
      Assert.Equal(HttpStatusCode.TooManyRequests, ch2Blocked.StatusCode);
      using var doc = JsonDocument.Parse(await ch2Blocked.Content.ReadAsStringAsync());
      Assert.Equal("audio.user_daily_quota_exceeded", doc.RootElement.GetProperty("code").GetString());

      // Capítulo 1 já cacheado continua 200 OK mesmo com cota diária esgotada.
      var ch1Cached = await quotaClient.GetAsync("/api/v1/audio/biblia/capitulos/1");
      Assert.Equal(HttpStatusCode.OK, ch1Cached.StatusCode);
    }

    // 2. Testa circuit breaker mensal = 5 caracteres (bloqueia capítulo 2 com 503, mantém capítulo 1 cacheado 200 OK).
    using (var budgetFactory = new LiturgWebApplicationFactory(
      _sql,
      settingsOverrides: new Dictionary<string, string?>
      {
        ["Audio:Limits:MaxOnDemandGenerationsPerUserPerDay"] = "50",
        ["Audio:Limits:MonthlyCharacterBudget"] = "5"
      }))
    {
      var budgetClient = budgetFactory.CreateClient();
      var token = await RegisterActiveSubscriberAsync(budgetClient, budgetFactory);
      budgetClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

      var ch2CircuitBroken = await budgetClient.GetAsync("/api/v1/audio/biblia/capitulos/2");
      Assert.Equal(HttpStatusCode.ServiceUnavailable, ch2CircuitBroken.StatusCode);
      using var doc = JsonDocument.Parse(await ch2CircuitBroken.Content.ReadAsStringAsync());
      Assert.Equal("audio.monthly_budget_exceeded", doc.RootElement.GetProperty("code").GetString());

      var ch1StillCached = await budgetClient.GetAsync("/api/v1/audio/biblia/capitulos/1");
      Assert.Equal(HttpStatusCode.OK, ch1StillCached.StatusCode);
    }
  }

  private static async Task CleanAudioTablesAsync(IServiceProvider services)
  {
    await using var scope = services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<AudioDbContext>();
    await db.Database.ExecuteSqlRawAsync("DELETE FROM [audio].[TtsUsageEvents]; DELETE FROM [audio].[AudioTracks];");
  }

  private static async Task SeedMinimalBibleChaptersAsync(IServiceProvider services)
  {
    await using var scope = services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<BibleDbContext>();
    await db.Database.MigrateAsync();

    var existingCount = await db.Chapters.CountAsync();
    if (existingCount == BibleModule.ExpectedChapterCount)
    {
      return;
    }

    var bibleJsonPath = LocateRealBibleJsonPath();
    await using var stream = File.OpenRead(bibleJsonPath);
    var parseResult = await BibleCorpusJsonSerializer.DeserializeAsync(stream);
    Assert.True(parseResult.IsSuccess, parseResult.IsFailure ? parseResult.Error.Message : string.Empty);

    var ingest = scope.ServiceProvider.GetRequiredService<IngestBibleCorpusCommand>();
    var result = await ingest.ExecuteAsync(new IngestBibleCorpusRequest(parseResult.Value, DryRun: false));
    Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : string.Empty);
  }

  private static string LocateRealBibleJsonPath()
  {
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null)
    {
      var candidate = Path.Combine(dir.FullName, "docs", "data_fonts", "biblia-catolica.json");
      if (File.Exists(candidate))
      {
        return candidate;
      }

      dir = dir.Parent;
    }

    throw new FileNotFoundException("Arquivo docs/data_fonts/biblia-catolica.json não encontrado a partir do diretório de testes.");
  }

  private static async Task<string> RegisterAndGetAccessTokenAsync(HttpClient client)
  {
    var email = $"audio-{Guid.NewGuid():N}@liturg.test";
    var register = await client.PostAsJsonAsync(
      "/conta/cadastro",
      new { email, password = "Password123!", displayName = "Assinante Áudio" });
    register.EnsureSuccessStatusCode();

    using var doc = JsonDocument.Parse(await register.Content.ReadAsStringAsync());
    return doc.RootElement.GetProperty("accessToken").GetString()!;
  }

  private static async Task<string> RegisterActiveSubscriberAsync(
    HttpClient client,
    LiturgWebApplicationFactory factory)
  {
    var token = await RegisterAndGetAccessTokenAsync(client);

    factory.ReceiptState.Next = Result.Success(
      new VerifiedSubscriptionReceipt(
        SubscriptionProvider.Stripe,
        ExternalSubscriptionId.Create($"sub_audio_{Guid.NewGuid():N}").Value,
        PlanCode.Create("liturg_mensal").Value,
        SubscriptionStatus.Active,
        DateTimeOffset.UtcNow.AddDays(30)));

    using var req = new HttpRequestMessage(HttpMethod.Post, "/assinaturas/recibos/verificar")
    {
      Content = JsonContent.Create(new VerifyReceiptRequest("stripe", $"cs_audio_{Guid.NewGuid():N}", "liturg_mensal"))
    };
    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

    var verify = await client.SendAsync(req);
    verify.EnsureSuccessStatusCode();
    return token;
  }

  private static LiveLiturgyPayload CreateSampleLiveLiturgy() => new(
    CelebrationTitle: "Sexto Dia na Oitava do Natal",
    RawColor: "branco",
    FirstReading: new LiveLiturgyReading("1Jo 2,12-17", "Primeira Leitura", "Filhinhos, eu vos escrevo porque os vossos pecados foram perdoados."),
    Psalm: new LiveLiturgyPsalm("Sl 95(96)", "Alegre-se o céu e exulte a terra.", "Cantai ao Senhor um canto novo, cantai ao Senhor, terra inteira."),
    SecondReading: null,
    Gospel: new LiveLiturgyReading("Lc 2,36-40", "Evangelho", "Naquele tempo, havia uma profetisa chamada Ana, filha de Fanuel."),
    Prayers: null);

  private static async Task ClearLiturgyDayCacheAsync(IServiceProvider services, string dateKey)
  {
    await using var scope = services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<LiturgyDbContext>();
    await db.DayCache.Where(e => e.DateKey == dateKey).ExecuteDeleteAsync();
  }
}
