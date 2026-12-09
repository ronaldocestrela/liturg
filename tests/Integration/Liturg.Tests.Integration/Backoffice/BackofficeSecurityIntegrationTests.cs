using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Liturg.Modules.Account.Domain;
using Liturg.Modules.Backoffice.Api;
using Liturg.Modules.Backoffice.Application;
using Liturg.Modules.Backoffice.Infrastructure.Persistence;
using Liturg.Tests.Integration.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Tests.Integration.Backoffice;

[Collection(nameof(SqlIntegrationCollection))]
public sealed class BackofficeSecurityIntegrationTests(SqlServerFixture sql)
{
  [Fact]
  public async Task Client_jwt_is_rejected_on_admin_routes_and_backoffice_jwt_is_rejected_on_client_routes()
  {
    await using var factory = new LiturgWebApplicationFactory(sql);
    using var client = factory.CreateClient();

    var userEmail = $"user-{Guid.NewGuid():N}@liturg.test";
    var register = await client.PostAsJsonAsync(
      "/conta/cadastro",
      new { email = userEmail, password = "SenhaForte123", displayName = "Fiel Comum" });
    register.EnsureSuccessStatusCode();
    var clientSession = await register.Content.ReadFromJsonAsync<JsonElement>();
    var clientAccessToken = clientSession.GetProperty("accessToken").GetString()!;
    var clientRefreshToken = clientSession.GetProperty("refreshToken").GetString()!;

    // 1. JWT comum (aud: liturg-clients) deve receber 401 em /api/v1/admin/*
    using (var adminReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/auth/me"))
    {
      adminReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", clientAccessToken);
      var adminResp = await client.SendAsync(adminReq);
      Assert.Equal(HttpStatusCode.Unauthorized, adminResp.StatusCode);
    }

    // 2. Refresh token do app público deve ser rejeitado em /api/v1/admin/auth/refresh
    var crossRefreshResp = await client.PostAsJsonAsync(
      "/api/v1/admin/auth/refresh",
      new BackofficeRefreshRequest(clientRefreshToken));
    Assert.Equal(HttpStatusCode.Unauthorized, crossRefreshResp.StatusCode);

    // 3. Conta comum (Role = User) deve receber 403 em /api/v1/admin/auth/login e registrar auditoria
    var deniedLogin = await client.PostAsJsonAsync(
      "/api/v1/admin/auth/login",
      new BackofficeLoginRequest(userEmail, "SenhaForte123"));
    Assert.Equal(HttpStatusCode.Forbidden, deniedLogin.StatusCode);

    // 4. Criar Admin e confirmar que JWT administrativo (aud: liturg-backoffice) é aceito em /api/v1/admin/auth/me
    //    e rejeitado (401) em /conta/favoritos.
    var adminEmail = $"admin-{Guid.NewGuid():N}@liturg.test";
    await SeedOperatorAsync(factory, adminEmail, "SenhaForte123", AccountRole.Admin);

    var adminLoginResp = await client.PostAsJsonAsync(
      "/api/v1/admin/auth/login",
      new BackofficeLoginRequest(adminEmail, "SenhaForte123"));
    Assert.Equal(HttpStatusCode.OK, adminLoginResp.StatusCode);
    Assert.Contains("no-store", adminLoginResp.Headers.CacheControl?.ToString() ?? string.Empty);

    var adminSession = await adminLoginResp.Content.ReadFromJsonAsync<BackofficeSessionContract>();
    Assert.NotNull(adminSession);
    Assert.Equal("Admin", adminSession.Operator.Role);

    var parsedJwt = new JwtSecurityTokenHandler().ReadJwtToken(adminSession.AccessToken);
    Assert.Contains(BackofficeAuthConstants.Audience, parsedJwt.Audiences);
    Assert.Contains(parsedJwt.Claims, c => c.Type is "role" or ClaimTypes.Role && c.Value == "Admin");

    using (var meReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/auth/me"))
    {
      meReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminSession.AccessToken);
      var meResp = await client.SendAsync(meReq);
      Assert.Equal(HttpStatusCode.OK, meResp.StatusCode);
      var profile = await meResp.Content.ReadFromJsonAsync<BackofficeOperatorContract>();
      Assert.Equal(adminEmail, profile!.Email);
      Assert.Equal("Admin", profile.Role);
    }

    using (var clientRouteReq = new HttpRequestMessage(HttpMethod.Get, "/conta/favoritos"))
    {
      clientRouteReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminSession.AccessToken);
      var clientRouteResp = await client.SendAsync(clientRouteReq);
      Assert.Equal(HttpStatusCode.Unauthorized, clientRouteResp.StatusCode);
    }

    // 5. Refresh rotativo + logout
    var refreshResp = await client.PostAsJsonAsync(
      "/api/v1/admin/auth/refresh",
      new BackofficeRefreshRequest(adminSession.RefreshToken));
    Assert.Equal(HttpStatusCode.OK, refreshResp.StatusCode);
    var rotated = await refreshResp.Content.ReadFromJsonAsync<BackofficeSessionContract>();
    Assert.NotNull(rotated);
    Assert.NotEqual(adminSession.RefreshToken, rotated.RefreshToken);

    using (var logoutReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/auth/logout"))
    {
      logoutReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", rotated.AccessToken);
      logoutReq.Content = JsonContent.Create(new BackofficeRefreshRequest(rotated.RefreshToken));
      var logoutResp = await client.SendAsync(logoutReq);
      Assert.Equal(HttpStatusCode.NoContent, logoutResp.StatusCode);
    }

    var afterLogoutRefresh = await client.PostAsJsonAsync(
      "/api/v1/admin/auth/refresh",
      new BackofficeRefreshRequest(rotated.RefreshToken));
    Assert.Equal(HttpStatusCode.Unauthorized, afterLogoutRefresh.StatusCode);

    // 6. Confirma auditoria persistida em backoffice.AdminAuditLogs
    await using var scope = factory.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<BackofficeDbContext>();
    var actions = await db.AdminAuditLogs
      .AsNoTracking()
      .Where(e => e.ActorEmail == adminEmail || e.ActorEmail == userEmail)
      .Select(e => e.Action)
      .ToListAsync();

    Assert.Contains("auth.login.denied", actions);
    Assert.Contains("auth.login.succeeded", actions);
    Assert.Contains("auth.logout", actions);
  }

  [Fact]
  public async Task Rbac_policies_enforce_role_matrix_for_analyst_support_and_admin()
  {
    await using var factory = new LiturgWebApplicationFactory(sql);
    using var _ = factory.CreateClient();

    await using var scope = factory.Services.CreateAsyncScope();
    var authz = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();

    static ClaimsPrincipal BuildPrincipal(string role) =>
      new(new ClaimsIdentity(
        [
          new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
          new Claim(ClaimTypes.Role, role)
        ],
        BackofficeAuthConstants.AuthenticationScheme));

    var user = BuildPrincipal("User");
    var analyst = BuildPrincipal("Analyst");
    var support = BuildPrincipal("Support");
    var admin = BuildPrincipal("Admin");

    Assert.False((await authz.AuthorizeAsync(user, BackofficeAuthConstants.PolicyRead)).Succeeded);
    Assert.False((await authz.AuthorizeAsync(user, BackofficeAuthConstants.PolicySupport)).Succeeded);
    Assert.False((await authz.AuthorizeAsync(user, BackofficeAuthConstants.PolicyAdmin)).Succeeded);

    Assert.True((await authz.AuthorizeAsync(analyst, BackofficeAuthConstants.PolicyRead)).Succeeded);
    Assert.False((await authz.AuthorizeAsync(analyst, BackofficeAuthConstants.PolicySupport)).Succeeded);
    Assert.False((await authz.AuthorizeAsync(analyst, BackofficeAuthConstants.PolicyAdmin)).Succeeded);

    Assert.True((await authz.AuthorizeAsync(support, BackofficeAuthConstants.PolicyRead)).Succeeded);
    Assert.True((await authz.AuthorizeAsync(support, BackofficeAuthConstants.PolicySupport)).Succeeded);
    Assert.False((await authz.AuthorizeAsync(support, BackofficeAuthConstants.PolicyAdmin)).Succeeded);

    Assert.True((await authz.AuthorizeAsync(admin, BackofficeAuthConstants.PolicyRead)).Succeeded);
    Assert.True((await authz.AuthorizeAsync(admin, BackofficeAuthConstants.PolicySupport)).Succeeded);
    Assert.True((await authz.AuthorizeAsync(admin, BackofficeAuthConstants.PolicyAdmin)).Succeeded);
  }

  [Fact]
  public async Task Suspended_operator_is_blocked_immediately_even_with_valid_backoffice_jwt()
  {
    await using var factory = new LiturgWebApplicationFactory(sql);
    using var client = factory.CreateClient();

    var email = $"support-{Guid.NewGuid():N}@liturg.test";
    var userId = await SeedOperatorAsync(factory, email, "SenhaForte123", AccountRole.Support);

    var loginResp = await client.PostAsJsonAsync(
      "/api/v1/admin/auth/login",
      new BackofficeLoginRequest(email, "SenhaForte123"));
    loginResp.EnsureSuccessStatusCode();
    var session = (await loginResp.Content.ReadFromJsonAsync<BackofficeSessionContract>())!;

    // Suspende o operador diretamente no repositório de Account
    await using (var scope = factory.Services.CreateAsyncScope())
    {
      var repo = scope.ServiceProvider.GetRequiredService<IAccountRepository>();
      var existing = await repo.FindByIdAsync(userId, CancellationToken.None);
      var suspended = existing!.Suspend("Conta comprometida em teste", DateTimeOffset.UtcNow);
      Assert.True(suspended.IsSuccess);
      await repo.UpdateUserAsync(suspended.Value, CancellationToken.None);
    }

    // JWT BackofficeBearer já emitido deve receber 403 Forbidden com ProblemDetails
    using var meReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/auth/me");
    meReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
    var meResp = await client.SendAsync(meReq);
    Assert.Equal(HttpStatusCode.Forbidden, meResp.StatusCode);
    var problem = await meResp.Content.ReadFromJsonAsync<JsonElement>();
    Assert.Equal("account.suspended", problem.GetProperty("code").GetString());

    // Refresh também deve ser bloqueado com 403 Forbidden
    var refreshResp = await client.PostAsJsonAsync(
      "/api/v1/admin/auth/refresh",
      new BackofficeRefreshRequest(session.RefreshToken));
    Assert.Equal(HttpStatusCode.Forbidden, refreshResp.StatusCode);
  }

  [Fact]
  public async Task Bootstrap_admin_via_configuration_creates_admin_and_logs_audit()
  {
    var bootstrapEmail = $"bootstrap-{Guid.NewGuid():N}@liturg.test";
    var settings = new Dictionary<string, string?>
    {
      ["Backoffice:BootstrapAdmin:Email"] = bootstrapEmail,
      ["Backoffice:BootstrapAdmin:Password"] = "SenhaBootstrap123!",
      ["Backoffice:BootstrapAdmin:DisplayName"] = "Admin Inicial"
    };

    await using var factory = new LiturgWebApplicationFactory(sql, settingsOverrides: settings);
    using var client = factory.CreateClient();

    var loginResp = await client.PostAsJsonAsync(
      "/api/v1/admin/auth/login",
      new BackofficeLoginRequest(bootstrapEmail, "SenhaBootstrap123!"));
    Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
    var session = await loginResp.Content.ReadFromJsonAsync<BackofficeSessionContract>();
    Assert.Equal("Admin", session!.Operator.Role);

    await using var scope = factory.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<BackofficeDbContext>();
    var hasBootstrapAudit = await db.AdminAuditLogs
      .AsNoTracking()
      .AnyAsync(e => e.Action == "admin.bootstrap.created" && e.ActorEmail == "system");
    Assert.True(hasBootstrapAudit);
  }

  [Fact]
  public async Task Backoffice_cors_and_rate_limiting_policies_are_enforced()
  {
    var settings = new Dictionary<string, string?>
    {
      ["RateLimiting:BackofficeAuthPermitLimit"] = "2"
    };

    await using var factory = new LiturgWebApplicationFactory(sql, settingsOverrides: settings);
    using var client = factory.CreateClient();

    // CORS permitido para origem do Backoffice
    using (var allowedReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/auth/login"))
    {
      allowedReq.Headers.Add("Origin", "https://admin.liturg.test");
      allowedReq.Content = JsonContent.Create(new BackofficeLoginRequest("a@liturg.test", "errada123"));
      var resp = await client.SendAsync(allowedReq);
      Assert.True(resp.Headers.TryGetValues("Access-Control-Allow-Origin", out var values));
      Assert.Contains("https://admin.liturg.test", values);
    }

    // CORS bloqueado para origem não autorizada
    using (var blockedReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/auth/login"))
    {
      blockedReq.Headers.Add("Origin", "https://evil.example");
      blockedReq.Content = JsonContent.Create(new BackofficeLoginRequest("a@liturg.test", "errada123"));
      var resp = await client.SendAsync(blockedReq);
      Assert.False(resp.Headers.Contains("Access-Control-Allow-Origin"));
    }

    // 3ª requisição dentro da janela deve estourar BackofficeAuthPermitLimit = 2 -> 429 ProblemDetails
    var rateLimited = await client.PostAsJsonAsync(
      "/api/v1/admin/auth/login",
      new BackofficeLoginRequest("a@liturg.test", "errada123"));
    Assert.Equal(HttpStatusCode.TooManyRequests, rateLimited.StatusCode);
    var problem = await rateLimited.Content.ReadFromJsonAsync<JsonElement>();
    Assert.Equal("rate_limit.exceeded", problem.GetProperty("code").GetString());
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
}
