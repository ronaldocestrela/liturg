using Liturg.Client.Shared.ApiContracts;
using Liturg.Web.Client.Services;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Round-trip do cache de liturgia ao vivo no localStorage simulado.
/// </summary>
public sealed class LocalStorageLiturgyDayCacheTests
{
  private static LiturgyDayJson LiveSample() =>
    new(
      "2026-06-07",
      "7 de junho de 2026",
      "Domingo",
      "Domingo de cache",
      new LiturgyColorJson("Verde", "#2A6647"),
      new LiturgyReadingJson("Gn 1", "Título", "Texto 1"),
      new LiturgyPsalmJson("Sl 23", "R.", "Salmo"),
      null,
      new LiturgyReadingJson("Jo 3", "Ev", "Evangelho"),
      new LiturgyPrayersJson("", "Coleta", "", "", ""),
      "",
      "AoVivo");

  /// <summary>
  /// Grava e relê o JSON da mesma data.
  /// </summary>
  [Fact]
  public async Task Save_and_read_returns_same_day()
  {
    var js = new FakeLiturgStorageJsRuntime();
    var cache = new LocalStorageLiturgyDayCache(js);
    var json = LiveSample();

    await cache.SaveLiveAsync(json, CancellationToken.None);
    var read = await cache.TryGetLiveAsync(new DateOnly(2026, 6, 7), CancellationToken.None);

    Assert.NotNull(read);
    Assert.Equal("Domingo de cache", read!.CelebrationTitle);
  }

  /// <summary>
  /// Outra data não recebe o valor gravado.
  /// </summary>
  [Fact]
  public async Task Other_date_returns_null()
  {
    var js = new FakeLiturgStorageJsRuntime();
    var cache = new LocalStorageLiturgyDayCache(js);
    await cache.SaveLiveAsync(LiveSample(), CancellationToken.None);

    var read = await cache.TryGetLiveAsync(new DateOnly(2026, 6, 8), CancellationToken.None);

    Assert.Null(read);
  }

  /// <summary>
  /// Origem de catálogo não é persistida nem relida.
  /// </summary>
  [Fact]
  public async Task Non_live_origin_is_not_stored()
  {
    var js = new FakeLiturgStorageJsRuntime();
    var cache = new LocalStorageLiturgyDayCache(js);
    var catalog = LiveSample() with { Origin = "Catalogo" };

    await cache.SaveLiveAsync(catalog, CancellationToken.None);
    var read = await cache.TryGetLiveAsync(new DateOnly(2026, 6, 7), CancellationToken.None);

    Assert.Null(read);
  }
}