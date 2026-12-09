using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Liturg.Modules.Account.Domain;
using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.Modules.Backoffice.Api;
using Liturg.Tests.Integration.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Tests.Integration.Backoffice;

/// <summary>
/// Testes de integração ponta a ponta dos endpoints analíticos de LLM da Fase 4 contra SQL Server (ADR-0045).
/// </summary>
[Collection(nameof(SqlIntegrationCollection))]
public sealed class BackofficeLlmAnalyticsIntegrationTests(SqlServerFixture sql)
{
  [Fact]
  public async Task End_to_end_llm_analytics_overview_timeseries_models_top_users_anomalies_and_csv()
  {
    await using var factory = new LiturgWebApplicationFactory(sql);
    using var client = factory.CreateClient();

    var analystEmail = $"analyst-p4-{Guid.NewGuid():N}@liturg.test";
    var analystId = await SeedOperatorAsync(factory, analystEmail, "SenhaForte123", AccountRole.Analyst);
    var analystToken = await LoginBackofficeAsync(client, analystEmail, "SenhaForte123");

    // Cria dois usuários finais no app público para validar enriquecimento em top-users e bloqueio de JWT comum.
    var userAEmail = $"top-a-{Guid.NewGuid():N}@liturg.test";
    var userBEmail = $"top-b-{Guid.NewGuid():N}@liturg.test";
    var (userAId, clientAccessToken) = await RegisterClientUserAsync(client, factory, userAEmail, "Ana Clara");
    var (userBId, _) = await RegisterClientUserAsync(client, factory, userBEmail, "Pedro Paulo");

    // Janela histórica isolada para garantir determinismo absoluto mesmo em banco compartilhado na coleção SQL.
    var windowStart = new DateTimeOffset(2025, 7, 10, 0, 0, 0, TimeSpan.Zero);
    var windowEnd = new DateTimeOffset(2025, 7, 12, 23, 59, 59, TimeSpan.Zero);
    var nowUtc = DateTimeOffset.UtcNow;

    await using (var scope = factory.Services.CreateAsyncScope())
    {
      var usageRepo = scope.ServiceProvider.GetRequiredService<ILlmUsageEventRepository>();
      var quotaRepo = scope.ServiceProvider.GetRequiredService<IAssistantQuotaOverrideRepository>();

      // Override ativo de cota mensal (500.000 tokens) para User A.
      var ov = LlmQuotaOverride.Create(
        userAId,
        dailyMessageQuota: null,
        monthlyTokenQuota: 500_000,
        expiresAtUtc: nowUtc.AddDays(10),
        reason: "Teste Fase 4",
        updatedAtUtc: nowUtc,
        updatedByUserId: analystId).Value;
      var ovRes = await quotaRepo.UpsertAsync(ov);
      Assert.True(ovRes.IsSuccess);

      var events = new[]
      {
        // Dia 10, 10h — User A, completed, openai / gpt-4o-mini, com anomaly flag
        LlmUsageEvent.Create(
          new DateTimeOffset(2025, 7, 10, 10, 15, 0, TimeSpan.Zero),
          userAId, Guid.NewGuid(), "openai", "gpt-4o-mini", "text-embedding-3-small",
          1000, 400, 100, 1500, 0.120000m,
          retrievalMs: 20.0, ttftMs: 100.0, totalMs: 500.0, hitsCount: 5,
          outcome: LlmUsageOutcomes.Completed,
          anomalyFlags: ["high_request_cost"]).Value,

        // Dia 10, 11h — User A, completed, openai / gpt-4o-mini
        LlmUsageEvent.Create(
          new DateTimeOffset(2025, 7, 10, 11, 20, 0, TimeSpan.Zero),
          userAId, Guid.NewGuid(), "openai", "gpt-4o-mini", "text-embedding-3-small",
          2000, 800, 200, 3000, 0.240000m,
          retrievalMs: 40.0, ttftMs: 200.0, totalMs: 800.0, hitsCount: 6,
          outcome: LlmUsageOutcomes.Completed).Value,

        // Dia 11, 09h — User B, abstention, azure-openai / gpt-4.1-mini
        LlmUsageEvent.Create(
          new DateTimeOffset(2025, 7, 11, 9, 5, 0, TimeSpan.Zero),
          userBId, Guid.NewGuid(), "azure-openai", "gpt-4.1-mini", "text-embedding-3-large",
          500, 100, 50, 650, 0.050000m,
          retrievalMs: 60.0, ttftMs: 300.0, totalMs: 400.0, hitsCount: 1,
          outcome: LlmUsageOutcomes.Abstention).Value,

        // Dia 11, 14h — User B, provider_error (sem TTFT)
        LlmUsageEvent.Create(
          new DateTimeOffset(2025, 7, 11, 14, 0, 0, TimeSpan.Zero),
          userBId, Guid.NewGuid(), "azure-openai", "gpt-4.1-mini", "text-embedding-3-large",
          300, 0, 50, 350, 0.010000m,
          retrievalMs: 100.0, ttftMs: null, totalMs: 1200.0, hitsCount: 3,
          outcome: LlmUsageOutcomes.ProviderError,
          errorCode: "provider_timeout").Value,

        // Dia 12, 08h — User B, rejected_injection (sem TTFT, com fórmula maliciosa simulada em errorCode para testar sanitização CSV)
        LlmUsageEvent.Create(
          new DateTimeOffset(2025, 7, 12, 8, 30, 0, TimeSpan.Zero),
          userBId, null, null, null, null,
          0, 0, 0, 0, 0m,
          retrievalMs: 0.0, ttftMs: null, totalMs: 5.0, hitsCount: 0,
          outcome: LlmUsageOutcomes.RejectedInjection,
          errorCode: "=HYPERLINK(\"http://bad\")").Value,

        // Evento no mês UTC atual para User A (50.000 tokens -> 10% do override de 500.000)
        LlmUsageEvent.Create(
          nowUtc.AddMinutes(-5),
          userAId, Guid.NewGuid(), "openai", "gpt-4o-mini", "text-embedding-3-small",
          40_000, 9_000, 1_000, 50_000, 0.080000m,
          retrievalMs: 25.0, ttftMs: 150.0, totalMs: 600.0, hitsCount: 4,
          outcome: LlmUsageOutcomes.Completed).Value
      };

      foreach (var ev in events)
      {
        var append = await usageRepo.AppendAsync(ev);
        Assert.True(append.IsSuccess);
      }
    }

    var fromIso = Uri.EscapeDataString(windowStart.ToString("O"));
    var toIso = Uri.EscapeDataString(windowEnd.ToString("O"));

    // 1. Overview: custos, tokens por tipo, desfechos, taxa de abstenção e p95 SQL Server.
    using (var req = CreateAuthRequest(HttpMethod.Get, $"/api/v1/admin/llm/overview?from={fromIso}&to={toIso}", analystToken))
    {
      var resp = await client.SendAsync(req);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
      var overview = await resp.Content.ReadFromJsonAsync<AdminLlmOverviewContract>();
      Assert.NotNull(overview);
      Assert.Equal(5, overview.TotalRequests);
      Assert.Equal(0.420000m, overview.TotalEstimatedCostUsd);
      Assert.Equal(3800, overview.InputTokens);
      Assert.Equal(1300, overview.OutputTokens);
      Assert.Equal(400, overview.EmbeddingTokens);
      Assert.Equal(5500, overview.TotalTokens);
      Assert.Equal(2, overview.RequestsByOutcome[LlmUsageOutcomes.Completed]);
      Assert.Equal(1, overview.RequestsByOutcome[LlmUsageOutcomes.Abstention]);
      Assert.Equal(1, overview.RequestsByOutcome[LlmUsageOutcomes.ProviderError]);
      Assert.Equal(1, overview.RequestsByOutcome[LlmUsageOutcomes.RejectedInjection]);
      // 1 abstention / (2 completed + 1 abstention) = 0.3333
      Assert.Equal(0.3333, overview.AbstentionRate, precision: 4);
      Assert.Equal(1, overview.PromptInjectionBlockedCount);
      Assert.Equal(1, overview.ProviderErrorCount);
      Assert.Equal(1, overview.AnomalyEventCount);
      Assert.True(overview.P95RetrievalMs >= 60.0);
      Assert.NotNull(overview.AvgTtftMs);
      Assert.NotNull(overview.P95TtftMs);
      Assert.True(overview.P95TtftMs >= 200.0);
    }

    // 2. Timeseries (day e hour).
    using (var dayReq = CreateAuthRequest(HttpMethod.Get, $"/api/v1/admin/llm/timeseries?from={fromIso}&to={toIso}&granularity=day", analystToken))
    {
      var resp = await client.SendAsync(dayReq);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
      var ts = await resp.Content.ReadFromJsonAsync<AdminLlmTimeseriesContract>();
      Assert.NotNull(ts);
      Assert.Equal("day", ts.Granularity);
      Assert.Equal(3, ts.Buckets.Count);
      Assert.Equal(2, ts.Buckets[0].RequestCount);
      Assert.Equal(0.360000m, ts.Buckets[0].EstimatedCostUsd);
    }

    using (var hourReq = CreateAuthRequest(HttpMethod.Get, $"/api/v1/admin/llm/timeseries?from={fromIso}&to={toIso}&granularity=hour", analystToken))
    {
      var resp = await client.SendAsync(hourReq);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
      var ts = await resp.Content.ReadFromJsonAsync<AdminLlmTimeseriesContract>();
      Assert.NotNull(ts);
      Assert.Equal("hour", ts.Granularity);
      Assert.Equal(5, ts.Buckets.Count);
    }

    // 3. By-model.
    using (var modelReq = CreateAuthRequest(HttpMethod.Get, $"/api/v1/admin/llm/by-model?from={fromIso}&to={toIso}", analystToken))
    {
      var resp = await client.SendAsync(modelReq);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
      var byModel = await resp.Content.ReadFromJsonAsync<AdminLlmByModelContract>();
      Assert.NotNull(byModel);
      Assert.Equal(3, byModel.Items.Count);
      Assert.Equal("openai", byModel.Items[0].Provider);
      Assert.Equal("gpt-4o-mini", byModel.Items[0].ChatModel);
      Assert.Equal(0.360000m, byModel.Items[0].EstimatedCostUsd);
    }

    // 4. Top-users (ranking + enriquecimento Email/DisplayName + % cota mensal com override).
    using (var topReq = CreateAuthRequest(HttpMethod.Get, $"/api/v1/admin/llm/top-users?from={fromIso}&to={toIso}&limit=10", analystToken))
    {
      var resp = await client.SendAsync(topReq);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
      var top = await resp.Content.ReadFromJsonAsync<AdminLlmTopUsersContract>();
      Assert.NotNull(top);
      Assert.Equal(2, top.Items.Count);

      var first = top.Items[0];
      Assert.Equal(userAId, first.UserId);
      Assert.Equal(userAEmail, first.Email);
      Assert.Equal("Ana Clara", first.DisplayName);
      Assert.Equal(0.360000m, first.PeriodEstimatedCostUsd);
      Assert.Equal(50_000, first.CurrentMonthTokensUsed);
      Assert.Equal(500_000, first.EffectiveMonthlyTokenQuota);
      Assert.Equal(10.0, first.MonthlyQuotaUsagePercent);

      var second = top.Items[1];
      Assert.Equal(userBId, second.UserId);
      Assert.Equal(userBEmail, second.Email);
      Assert.Equal(0.060000m, second.PeriodEstimatedCostUsd);
    }

    // 5. Anomalies (retorna apenas high_request_cost, provider_error e rejected_injection = 3 eventos).
    using (var anomReq = CreateAuthRequest(HttpMethod.Get, $"/api/v1/admin/llm/anomalies?from={fromIso}&to={toIso}&page=1&pageSize=10", analystToken))
    {
      var resp = await client.SendAsync(anomReq);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
      var page = await resp.Content.ReadFromJsonAsync<AdminLlmAnomaliesPageContract>();
      Assert.NotNull(page);
      Assert.Equal(3, page.TotalCount);
      Assert.Equal(3, page.Items.Count);
    }

    // 6. Export CSV em streaming (text/csv, cabeçalho + 5 linhas + neutralização de formula injection).
    using (var csvReq = CreateAuthRequest(HttpMethod.Get, $"/api/v1/admin/llm/export.csv?from={fromIso}&to={toIso}", analystToken))
    {
      var resp = await client.SendAsync(csvReq);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
      Assert.Equal("text/csv", resp.Content.Headers.ContentType?.MediaType);
      Assert.Contains("liturg-llm-usage-20250710-20250712.csv", resp.Content.Headers.ContentDisposition?.ToString() ?? string.Empty);

      var csvBody = await resp.Content.ReadAsStringAsync();
      var lines = csvBody.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
      Assert.Equal(6, lines.Length); // 1 header + 5 linhas na janela
      Assert.StartsWith("id,occurred_at_utc,user_id,", lines[0]);
      Assert.Contains("'=HYPERLINK", csvBody);
    }

    // 7. Validação de erro 400 ProblemDetails e bloqueio de JWT de cliente comum (401).
    using (var invalidReq = CreateAuthRequest(HttpMethod.Get, $"/api/v1/admin/llm/overview?from={toIso}&to={fromIso}", analystToken))
    {
      var resp = await client.SendAsync(invalidReq);
      Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    using (var clientJwtReq = CreateAuthRequest(HttpMethod.Get, $"/api/v1/admin/llm/overview?from={fromIso}&to={toIso}", clientAccessToken))
    {
      var resp = await client.SendAsync(clientJwtReq);
      Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }
  }

  private static HttpRequestMessage CreateAuthRequest(HttpMethod method, string url, string bearerToken)
  {
    var req = new HttpRequestMessage(method, url);
    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
    return req;
  }

  private static async Task<string> LoginBackofficeAsync(HttpClient client, string email, string password)
  {
    var resp = await client.PostAsJsonAsync("/api/v1/admin/auth/login", new BackofficeLoginRequest(email, password));
    resp.EnsureSuccessStatusCode();
    var session = await resp.Content.ReadFromJsonAsync<BackofficeSessionContract>();
    return session!.AccessToken;
  }

  private static async Task<Guid> SeedOperatorAsync(
    LiturgWebApplicationFactory factory,
    string email,
    string password,
    AccountRole role)
  {
    await using var scope = factory.Services.CreateAsyncScope();
    var repo = scope.ServiceProvider.GetRequiredService<IAccountRepository>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

    var created = await repo.CreateUserAsync(email.ToLowerInvariant(), $"Operador {role}", hasher.Hash(password), CancellationToken.None);
    var updated = created.WithRole(role);
    await repo.UpdateUserAsync(updated, CancellationToken.None);
    return updated.Id;
  }

  private static async Task<(Guid UserId, string AccessToken)> RegisterClientUserAsync(
    HttpClient client,
    LiturgWebApplicationFactory factory,
    string email,
    string displayName)
  {
    var resp = await client.PostAsJsonAsync(
      "/conta/cadastro",
      new { email, password = "SenhaForte123", displayName });
    resp.EnsureSuccessStatusCode();
    var session = await resp.Content.ReadFromJsonAsync<JsonElement>();
    var accessToken = session.GetProperty("accessToken").GetString()!;

    await using var scope = factory.Services.CreateAsyncScope();
    var repo = scope.ServiceProvider.GetRequiredService<IAccountRepository>();
    var user = await repo.FindByEmailAsync(email.ToLowerInvariant(), CancellationToken.None);
    return (user!.Id, accessToken);
  }
}
