using Bunit;
using Liturg.Backoffice.Components.Pages;
using Liturg.Backoffice.Contracts;
using Liturg.Backoffice.Services;
using Liturg.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Tests.Ui.Backoffice;

/// <summary>
/// Testes de interface (<c>bUnit</c>) da listagem de usuários (<c>/usuarios</c>) e chips rápidos.
/// </summary>
public sealed class BackofficeUsersListTests
{
  [Fact]
  public void Chip_Proximos_da_cota_exibe_usuarios_acima_de_80_por_cento()
  {
    using var ctx = new BunitContext();
    var clock = new FakeBackofficeClock();
    AdminUsersQueryFilter? lastFilter = null;

    var api = new FakeBackofficeApiClient
    {
      OnListUsers = filter =>
      {
        lastFilter = filter;
        return Result.Success(new AdminUserListPageModel(
          [new AdminUserListItemModel(Guid.NewGuid(), "joao@liturg.app", "João", "Active", "User", clock.UtcNow.AddDays(-10), null, null, null, null)],
          1, 20, 1));
      },
      OnGetLlmTopUsers = () => Result.Success(new AdminLlmTopUsersModel(
        clock.UtcNow.AddDays(-8),
        clock.UtcNow,
        100,
        [
          new AdminLlmTopUserItemModel(Guid.NewGuid(), "alto@liturg.app", "Alto Consumo", 50, 50, 450_000, 3.1m, 450_000, 500_000, 90.0),
          new AdminLlmTopUserItemModel(Guid.NewGuid(), "baixo@liturg.app", "Baixo Consumo", 5, 5, 20_000, 0.1m, 20_000, 500_000, 4.0)
        ]))
    };

    ctx.Services.AddSingleton<IBackofficeClock>(clock);
    ctx.Services.AddSingleton<IBackofficeApiClient>(api);

    var cut = ctx.Render<UsersList>();

    Assert.Contains("joao@liturg.app", cut.Find("[data-bo-users-table=\"true\"]").TextContent, StringComparison.Ordinal);

    cut.Find("[data-bo-chip-suspended=\"true\"]").Click();
    Assert.Equal("Suspended", lastFilter?.Status);

    cut.Find("[data-bo-chip-nearquota=\"true\"]").Click();
    var nearQuotaSection = cut.Find("[data-bo-nearquota-section=\"true\"]");
    Assert.Contains("alto@liturg.app", nearQuotaSection.TextContent, StringComparison.Ordinal);
    Assert.DoesNotContain("baixo@liturg.app", nearQuotaSection.TextContent, StringComparison.Ordinal);
  }
}
