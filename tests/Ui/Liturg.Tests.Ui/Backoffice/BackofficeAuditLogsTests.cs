using Bunit;
using Liturg.Backoffice.Components.Pages;
using Liturg.Backoffice.Contracts;
using Liturg.Backoffice.Services;
using Liturg.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Tests.Ui.Backoffice;

/// <summary>
/// Testes de interface (<c>bUnit</c>) da tela de trilha de auditoria (<c>/auditoria</c>).
/// </summary>
public sealed class BackofficeAuditLogsTests
{
  [Fact]
  public void Renderiza_registros_de_auditoria_e_aplica_filtros_por_ator_e_acao()
  {
    using var ctx = new BunitContext();
    var clock = new FakeBackofficeClock();
    AdminAuditLogsQueryFilter? lastFilter = null;

    var api = new FakeBackofficeApiClient
    {
      OnListAuditLogs = filter =>
      {
        lastFilter = filter;
        return Result.Success(new AdminAuditLogPageModel(
          [
            new AdminAuditLogItemModel(
              Guid.NewGuid(),
              clock.UtcNow.AddHours(-1),
              Guid.NewGuid(),
              "admin@liturg.app",
              "UserSuspended",
              "User",
              "user-123",
              "Violação de termos reportada #55",
              "{\"revoked\":2}",
              "127.0.0.1")
          ],
          1, 20, 1));
      }
    };

    ctx.Services.AddSingleton<IBackofficeClock>(clock);
    ctx.Services.AddSingleton<IBackofficeApiClient>(api);
    ctx.Services.AddSingleton<BackofficeDateRangeState>();

    var cut = ctx.Render<AuditLogs>();

    var table = cut.Find("[data-bo-audit-table=\"true\"]");
    Assert.Contains("UserSuspended", table.TextContent, StringComparison.Ordinal);
    Assert.Contains("Violação de termos reportada #55", table.TextContent, StringComparison.Ordinal);

    cut.Find("[data-bo-audit-actor=\"true\"]").Change("suporte@liturg.app");
    cut.Find("[data-bo-audit-action=\"true\"]").Change("UserSessionsRevoked");
    cut.Find("form").Submit();

    Assert.Equal("suporte@liturg.app", lastFilter?.ActorEmail);
    Assert.Equal("UserSessionsRevoked", lastFilter?.Action);
  }
}
