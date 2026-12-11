using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Liturg.Modules.Account.Domain;
using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.Modules.Backoffice.Api;
using Liturg.Modules.Backoffice.Infrastructure.Persistence;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;
using Liturg.Tests.Integration.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Liturg.Tests.Integration.Backoffice;

/// <summary>
/// Testes de integração ponta a ponta dos endpoints administrativos da Fase 3 (usuários, assinaturas, cotas LLM, papéis e auditoria).
/// </summary>
[Collection(nameof(SqlIntegrationCollection))]
public sealed class BackofficeUserManagementIntegrationTests(SqlServerFixture sql)
{
  [Fact]
  public async Task End_to_end_user_management_lifecycle_subscription_quota_role_and_audit()
  {
    await using var factory = new LiturgWebApplicationFactory(sql);
    using var client = factory.CreateClient();

    var adminEmail = $"admin-p3-{Guid.NewGuid():N}@liturg.test";
    var supportEmail = $"support-p3-{Guid.NewGuid():N}@liturg.test";
    var analystEmail = $"analyst-p3-{Guid.NewGuid():N}@liturg.test";

    await SeedOperatorAsync(factory, adminEmail, "SenhaForte123", AccountRole.Admin);
    await SeedOperatorAsync(factory, supportEmail, "SenhaForte123", AccountRole.Support);
    await SeedOperatorAsync(factory, analystEmail, "SenhaForte123", AccountRole.Analyst);

    var adminToken = await LoginBackofficeAsync(client, adminEmail, "SenhaForte123");
    var supportToken = await LoginBackofficeAsync(client, supportEmail, "SenhaForte123");
    var analystToken = await LoginBackofficeAsync(client, analystEmail, "SenhaForte123");

    // Cria usuário comum no app público e grava uma conversa privada do Assistente (não pode vazar na visão 360°).
    var targetEmail = $"fiel-p3-{Guid.NewGuid():N}@liturg.test";
    var registerResp = await client.PostAsJsonAsync(
      "/conta/cadastro",
      new { email = targetEmail, password = "SenhaForte123", displayName = "Maria Fiel" });
    registerResp.EnsureSuccessStatusCode();
    var clientSession = await registerResp.Content.ReadFromJsonAsync<JsonElement>();
    var clientAccessToken = clientSession.GetProperty("accessToken").GetString()!;
    var clientRefreshToken = clientSession.GetProperty("refreshToken").GetString()!;

    var targetUserId = await FindUserIdByEmailAsync(factory, targetEmail);
    const string secretConversationText = "CONFISSAO_PRIVADA_NUNCA_EXPOR_NO_BACKOFFICE";
    await SeedPrivateAssistantMessageAsync(factory, targetUserId, secretConversationText);

    // 1. Listagem paginada e filtrada (Analyst pode ler; busca por e-mail e subscriptionStatus=none).
    using (var listReq = CreateAuthRequest(HttpMethod.Get, $"/api/v1/admin/users?search={Uri.EscapeDataString(targetEmail)}&subscriptionStatus=none", analystToken))
    {
      var listResp = await client.SendAsync(listReq);
      Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
      var page = await listResp.Content.ReadFromJsonAsync<AdminUserListPageContract>();
      Assert.NotNull(page);
      Assert.Single(page.Items);
      Assert.Equal(targetUserId, page.Items[0].UserId);
      Assert.Null(page.Items[0].Subscription);
    }

    // 2. Analyst bloqueado (403) em mutação de suspensão.
    using (var analystSuspend = CreateAuthRequest(HttpMethod.Post, $"/api/v1/admin/users/{targetUserId}/suspend", analystToken, new AdminActionReasonRequest("Teste")))
    {
      var resp = await client.SendAsync(analystSuspend);
      Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    // 3. Support bloqueado (403) em override de assinatura e alteração de papel (exclusivos de Admin).
    using (var supportSub = CreateAuthRequest(
      HttpMethod.Post,
      $"/api/v1/admin/users/{targetUserId}/subscription/override",
      supportToken,
      new AdminSubscriptionOverrideRequest("Active", "courtesy_pro", DateTimeOffset.UtcNow.AddDays(30), "Cortesia")))
    {
      var resp = await client.SendAsync(supportSub);
      Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    using (var supportRole = CreateAuthRequest(
      HttpMethod.Put,
      $"/api/v1/admin/users/{targetUserId}/role",
      supportToken,
      new AdminChangeRoleRequest("Analyst", "Promoção")))
    {
      var resp = await client.SendAsync(supportRole);
      Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    // 4. Admin concede assinatura manual (cortesia) e filtra por subscriptionStatus=Active&provider=manual.
    using (var grantSub = CreateAuthRequest(
      HttpMethod.Post,
      $"/api/v1/admin/users/{targetUserId}/subscription/override",
      adminToken,
      new AdminSubscriptionOverrideRequest("Active", "courtesy_pro", DateTimeOffset.UtcNow.AddDays(30), "Cortesia de suporte #42")))
    {
      var resp = await client.SendAsync(grantSub);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
      var sub = await resp.Content.ReadFromJsonAsync<AdminSubscriptionSummaryContract>();
      Assert.NotNull(sub);
      Assert.True(sub.HasActiveAccess);
      Assert.Equal("Manual", sub.Provider);
      Assert.Equal("courtesy_pro", sub.PlanCode);
    }

    using (var filterSub = CreateAuthRequest(HttpMethod.Get, $"/api/v1/admin/users?search={Uri.EscapeDataString(targetEmail)}&subscriptionStatus=Active&provider=manual", analystToken))
    {
      var resp = await client.SendAsync(filterSub);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
      var page = await resp.Content.ReadFromJsonAsync<AdminUserListPageContract>();
      Assert.Single(page!.Items);
      Assert.Equal("Manual", page.Items[0].Subscription?.Provider);
    }

    // 5. Support define override temporário de cota LLM.
    using (var quotaReq = CreateAuthRequest(
      HttpMethod.Put,
      $"/api/v1/admin/users/{targetUserId}/llm-quota",
      supportToken,
      new AdminLlmQuotaOverrideRequest(150, 400_000, DateTimeOffset.UtcNow.AddDays(7), "Estudo catequético intensivo")))
    {
      var resp = await client.SendAsync(quotaReq);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
      var quota = await resp.Content.ReadFromJsonAsync<AdminUserAssistantQuotaContract>();
      Assert.NotNull(quota);
      Assert.Equal(150, quota.EffectiveDailyMessageQuota);
      Assert.Equal(400_000, quota.EffectiveMonthlyTokenQuota);
      Assert.NotNull(quota.ActiveOverride);
    }

    // 6. Visão 360° retorna conta, assinatura, contagem de sessões e cotas — SEM vazar o texto privado da conversa!
    using (var detailReq = CreateAuthRequest(HttpMethod.Get, $"/api/v1/admin/users/{targetUserId}", analystToken))
    {
      var resp = await client.SendAsync(detailReq);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
      var rawJson = await resp.Content.ReadAsStringAsync();
      Assert.DoesNotContain(secretConversationText, rawJson, StringComparison.OrdinalIgnoreCase);

      var detail = JsonSerializer.Deserialize<AdminUser360Contract>(rawJson, new JsonSerializerOptions(JsonSerializerDefaults.Web));
      Assert.NotNull(detail);
      Assert.Equal(targetEmail, detail.Account.Email);
      Assert.Equal(1, detail.Assistant.SessionCount);
      Assert.Equal(150, detail.Assistant.EffectiveDailyMessageQuota);
      Assert.True(detail.Subscription.CurrentSubscription?.HasActiveAccess);
    }

    // 7. Support revoga sessões globais -> refresh token do app falha.
    using (var revokeReq = CreateAuthRequest(
      HttpMethod.Post,
      $"/api/v1/admin/users/{targetUserId}/sessions/revoke",
      supportToken,
      new AdminActionReasonRequest("Dispositivo perdido")))
    {
      var resp = await client.SendAsync(revokeReq);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
      var revoked = await resp.Content.ReadFromJsonAsync<AdminUserSessionsRevokedContract>();
      Assert.True(revoked!.RevokedClientRefreshTokens >= 1);
    }

    var refreshAfterRevoke = await client.PostAsJsonAsync("/conta/atualizar-token", new { refreshToken = clientRefreshToken });
    Assert.Equal(HttpStatusCode.BadRequest, refreshAfterRevoke.StatusCode);

    // 8. Support suspende a conta -> JWT já emitido do cliente recebe 403 account.suspended imediatamente.
    using (var suspendReq = CreateAuthRequest(
      HttpMethod.Post,
      $"/api/v1/admin/users/{targetUserId}/suspend",
      supportToken,
      new AdminActionReasonRequest("Uso indevido confirmado")))
    {
      var resp = await client.SendAsync(suspendReq);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
      var suspended = await resp.Content.ReadFromJsonAsync<AdminUserLifecycleContract>();
      Assert.Equal("Suspended", suspended!.Status);
    }

    using (var clientFavReq = new HttpRequestMessage(HttpMethod.Get, "/conta/favoritos"))
    {
      clientFavReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", clientAccessToken);
      var resp = await client.SendAsync(clientFavReq);
      Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    // 9. Support reativa a conta -> volta a Active.
    using (var reactivateReq = CreateAuthRequest(
      HttpMethod.Post,
      $"/api/v1/admin/users/{targetUserId}/reactivate",
      supportToken,
      new AdminActionReasonRequest("Situação regularizada")))
    {
      var resp = await client.SendAsync(reactivateReq);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
      var reactivated = await resp.Content.ReadFromJsonAsync<AdminUserLifecycleContract>();
      Assert.Equal("Active", reactivated!.Status);
    }

    // 10. Admin promove e depois rebaixa papel do usuário.
    using (var promoteReq = CreateAuthRequest(
      HttpMethod.Put,
      $"/api/v1/admin/users/{targetUserId}/role",
      adminToken,
      new AdminChangeRoleRequest("Analyst", "Acesso temporário de análise")))
    {
      var resp = await client.SendAsync(promoteReq);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
      var changed = await resp.Content.ReadFromJsonAsync<AdminUserRoleChangedContract>();
      Assert.Equal("User", changed!.PreviousRole);
      Assert.Equal("Analyst", changed.NewRole);
    }

    // 11. Consulta paginada e filtrável em GET /api/v1/admin/audit-logs confirma todas as ações gravadas.
    using (var auditReq = CreateAuthRequest(
      HttpMethod.Get,
      $"/api/v1/admin/audit-logs?targetId={targetUserId}&page=1&pageSize=20",
      analystToken))
    {
      var resp = await client.SendAsync(auditReq);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
      var auditPage = await resp.Content.ReadFromJsonAsync<AdminAuditLogPageContract>();
      Assert.NotNull(auditPage);

      var actions = auditPage.Items.Select(i => i.Action).ToHashSet(StringComparer.Ordinal);
      Assert.Contains("user.subscription.override", actions);
      Assert.Contains("user.llm_quota.override", actions);
      Assert.Contains("user.sessions.revoke", actions);
      Assert.Contains("user.suspend", actions);
      Assert.Contains("user.reactivate", actions);
      Assert.Contains("user.role.change", actions);
    }

    // 12. JWT comum (liturg-clients) é rejeitado com 401 nas rotas administrativas da Fase 3.
    using (var clientOnAdmin = CreateAuthRequest(HttpMethod.Get, "/api/v1/admin/users", clientAccessToken))
    {
      var resp = await client.SendAsync(clientOnAdmin);
      Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }
  }

  [Fact]
  public async Task Backoffice_exposes_external_customer_id_and_reconciles_stripe_subscription_with_rbac_and_audit()
  {
    await using var baseFactory = new LiturgWebApplicationFactory(sql);
    var expectedPeriodEnd = DateTimeOffset.UtcNow.AddDays(365);

    using var factory = baseFactory.WithWebHostBuilder(builder =>
    {
      builder.ConfigureTestServices(services =>
      {
        services.RemoveAll<ISubscriptionReconciliationGateway>();
        services.AddSingleton<ISubscriptionReconciliationGateway>(
          new StubReconciliationGateway(expectedPeriodEnd));
      });
    });

    using var client = factory.CreateClient();

    var supportEmail = $"support-rec-{Guid.NewGuid():N}@liturg.test";
    var analystEmail = $"analyst-rec-{Guid.NewGuid():N}@liturg.test";
    await SeedOperatorAsync(baseFactory, supportEmail, "SenhaForte123", AccountRole.Support);
    await SeedOperatorAsync(baseFactory, analystEmail, "SenhaForte123", AccountRole.Analyst);

    var supportToken = await LoginBackofficeAsync(client, supportEmail, "SenhaForte123");
    var analystToken = await LoginBackofficeAsync(client, analystEmail, "SenhaForte123");

    var targetEmail = $"fiel-rec-{Guid.NewGuid():N}@liturg.test";
    var registerResp = await client.PostAsJsonAsync("/conta/cadastro", new
    {
      email = targetEmail,
      password = "SenhaUsuario123",
      displayName = "Fiel Stripe"
    });
    registerResp.EnsureSuccessStatusCode();
    var targetUserId = await FindUserIdByEmailAsync(baseFactory, targetEmail);

    // Semeia assinatura Stripe + BillingCustomer para o usuário alvo.
    var externalSubId = $"sub_bo_{Guid.NewGuid():N}"[..24];
    var externalCusId = $"cus_bo_{Guid.NewGuid():N}"[..24];
    await using (var scope = factory.Services.CreateAsyncScope())
    {
      var subRepo = scope.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
      var customerRepo = scope.ServiceProvider.GetRequiredService<IBillingCustomerRepository>();
      var now = DateTimeOffset.UtcNow;

      var sub = Subscription.Create(
        targetUserId,
        PlanCode.Create("liturg_mensal").Value,
        SubscriptionStatus.GracePeriod,
        SubscriptionProvider.Stripe,
        ExternalSubscriptionId.Create(externalSubId).Value,
        SubscriptionPeriod.Create(now.AddDays(2)).Value,
        now).Value;
      await subRepo.UpsertAsync(sub);

      var customer = BillingCustomer.Create(
        targetUserId,
        SubscriptionProvider.Stripe,
        ExternalCustomerId.Create(externalCusId).Value,
        now).Value;
      await customerRepo.UpsertAsync(customer);
    }

    // 1. GET /api/v1/admin/users/{id} expõe ExternalCustomerId na aba Assinatura.
    using (var detailReq = CreateAuthRequest(HttpMethod.Get, $"/api/v1/admin/users/{targetUserId}", analystToken))
    {
      var resp = await client.SendAsync(detailReq);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
      var detail = await resp.Content.ReadFromJsonAsync<AdminUser360Contract>();
      Assert.NotNull(detail);
      Assert.Equal(externalCusId, detail.Subscription.ExternalCustomerId);
      Assert.Equal(externalSubId, detail.Subscription.CurrentSubscription!.ExternalSubscriptionId);
    }

    // 2. Analyst recebe 403 Forbidden ao tentar reconciliar.
    using (var analystRecReq = CreateAuthRequest(
      HttpMethod.Post,
      $"/api/v1/admin/users/{targetUserId}/subscription/reconcile",
      analystToken,
      new AdminActionReasonRequest("Tentativa indevida")))
    {
      var resp = await client.SendAsync(analystRecReq);
      Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    // 3. Support sem motivo recebe 400 Bad Request.
    using (var emptyReasonReq = CreateAuthRequest(
      HttpMethod.Post,
      $"/api/v1/admin/users/{targetUserId}/subscription/reconcile",
      supportToken,
      new AdminActionReasonRequest("   ")))
    {
      var resp = await client.SendAsync(emptyReasonReq);
      Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    // 4. Support com motivo válido reconcilia com a Stripe e grava auditoria.
    using (var okRecReq = CreateAuthRequest(
      HttpMethod.Post,
      $"/api/v1/admin/users/{targetUserId}/subscription/reconcile",
      supportToken,
      new AdminActionReasonRequest("Chamado #842 sincronização pós-pagamento")))
    {
      var resp = await client.SendAsync(okRecReq);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
      var summary = await resp.Content.ReadFromJsonAsync<AdminSubscriptionSummaryContract>();
      Assert.NotNull(summary);
      Assert.Equal("Active", summary.Status);
      Assert.Equal("liturg_anual", summary.PlanCode);
      Assert.True(summary.HasActiveAccess);
    }

    using (var auditReq = CreateAuthRequest(
      HttpMethod.Get,
      $"/api/v1/admin/audit-logs?targetId={targetUserId}&action=user.subscription.reconcile",
      analystToken))
    {
      var resp = await client.SendAsync(auditReq);
      Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
      var auditPage = await resp.Content.ReadFromJsonAsync<AdminAuditLogPageContract>();
      Assert.NotNull(auditPage);
      Assert.Single(auditPage.Items);
      Assert.Equal("user.subscription.reconcile", auditPage.Items[0].Action);
    }

    // 5. Assinatura Manual retorna 422 Unprocessable Entity (ErrorType.Conflict) ao tentar reconciliar.
    var manualEmail = $"fiel-manual-{Guid.NewGuid():N}@liturg.test";
    var manualReg = await client.PostAsJsonAsync("/conta/cadastro", new
    {
      email = manualEmail,
      password = "SenhaUsuario123",
      displayName = "Fiel Cortesia"
    });
    manualReg.EnsureSuccessStatusCode();
    var manualUserId = await FindUserIdByEmailAsync(baseFactory, manualEmail);

    await using (var scope = factory.Services.CreateAsyncScope())
    {
      var subRepo = scope.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
      var now = DateTimeOffset.UtcNow;
      var manualSub = Subscription.Create(
        manualUserId,
        PlanCode.Create("manual_courtesy").Value,
        SubscriptionStatus.Active,
        SubscriptionProvider.Manual,
        ExternalSubscriptionId.Create($"manual:{manualUserId:N}").Value,
        SubscriptionPeriod.Create(now.AddDays(30)).Value,
        now).Value;
      await subRepo.UpsertAsync(manualSub);
    }

    using (var manualRecReq = CreateAuthRequest(
      HttpMethod.Post,
      $"/api/v1/admin/users/{manualUserId}/subscription/reconcile",
      supportToken,
      new AdminActionReasonRequest("Teste de bloqueio manual")))
    {
      var resp = await client.SendAsync(manualRecReq);
      Assert.Equal(HttpStatusCode.UnprocessableEntity, resp.StatusCode);
    }
  }

  private sealed class StubReconciliationGateway(DateTimeOffset periodEndUtc) : ISubscriptionReconciliationGateway
  {
    public Task<Result<ReconciledSubscriptionSnapshot>> FetchSubscriptionAsync(
      SubscriptionProvider provider,
      ExternalSubscriptionId externalSubscriptionId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(new ReconciledSubscriptionSnapshot(
        SubscriptionProvider.Stripe,
        externalSubscriptionId,
        null,
        PlanCode.Create("liturg_anual").Value,
        SubscriptionStatus.Active,
        periodEndUtc,
        null)));
  }

  private static HttpRequestMessage CreateAuthRequest(HttpMethod method, string url, string bearerToken, object? body = null)
  {
    var req = new HttpRequestMessage(method, url);
    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
    if (body is not null)
    {
      req.Content = JsonContent.Create(body);
    }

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

  private static async Task<Guid> FindUserIdByEmailAsync(LiturgWebApplicationFactory factory, string email)
  {
    await using var scope = factory.Services.CreateAsyncScope();
    var repo = scope.ServiceProvider.GetRequiredService<IAccountRepository>();
    var user = await repo.FindByEmailAsync(email.ToLowerInvariant(), CancellationToken.None);
    return user!.Id;
  }

  private static async Task SeedPrivateAssistantMessageAsync(
    LiturgWebApplicationFactory factory,
    Guid userId,
    string secretText)
  {
    await using var scope = factory.Services.CreateAsyncScope();
    var repo = scope.ServiceProvider.GetRequiredService<IChatSessionRepository>();
    var now = DateTimeOffset.UtcNow;
    var session = ChatSession.Create(userId, "Conversa privada", now).Value;
    await repo.CreateAsync(session);

    var userMsg = ChatMessage.CreateUserMessage(session.Id, userId, secretText, now).Value;
    var assistantMsg = ChatMessage.CreateAssistantMessage(session.Id, userId, "Resposta privada", [], 20, now).Value;
    await repo.AppendExchangeAsync(session, userMsg, assistantMsg);
  }
}
