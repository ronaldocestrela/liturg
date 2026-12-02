using Liturg.Modules.Liturgy.Application;
using Liturg.Modules.Liturgy.Domain;
using Liturg.Tests.Integration.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Tests.Integration.Liturgy;

[Collection(nameof(SqlIntegrationCollection))]
public sealed class SqlLiturgyDayCacheTests(SqlServerFixture sql)
{
  [Fact]
  public async Task Grava_e_lê_de_volta_liturgia_resolvida()
  {
    using var factory = new LiturgWebApplicationFactory(sql);
    await using var scope = factory.Services.CreateAsyncScope();
    var cache = scope.ServiceProvider.GetRequiredService<ILiturgyDayCache>();

    var date = new DateOnly(2026, 12, 1);
    var expected = FallbackLiturgyCatalog.For(date);

    await cache.StoreAsync("2026-12-01", expected, CancellationToken.None);
    var actual = await cache.FindAsync("2026-12-01", CancellationToken.None);

    Assert.NotNull(actual);
    Assert.Equal(expected.Origin, actual.Origin);
    Assert.Equal(expected.Gospel.Reference, actual.Gospel.Reference);
    Assert.Equal(expected.LiturgicalColor.DisplayName, actual.LiturgicalColor.DisplayName);
  }
}