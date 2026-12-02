using System.Net;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Liturg.UI.Razor.Models;
using Microsoft.Extensions.Configuration;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Política online/offline do conteúdo no cliente.
/// </summary>
public sealed class LiturgyContentServiceFallbackTests
{
  private static readonly string LiveJson = """
    {
      "dateKey": "2026-06-07",
      "formattedDate": "7 de junho de 2026",
      "dayOfWeekLabel": "Domingo",
      "celebrationTitle": "Domingo",
      "liturgicalColor": { "displayName": "Verde", "badgeHex": "#2A6647" },
      "firstReading": { "reference": "Gn 1", "title": "Título", "text": "Texto 1" },
      "psalm": { "reference": "Sl 23", "refrain": "R.", "text": "Salmo" },
      "secondReading": null,
      "gospel": { "reference": "Jo 3", "title": "Ev", "text": "Evangelho" },
      "prayers": {
        "entranceAntiphon": "", "collect": "Coleta", "offerings": "",
        "communionAntiphon": "", "afterCommunion": ""
      },
      "meditation": "",
      "origin": "AoVivo"
    }
    """;

  /// <summary>
  /// Falha de rede aciona catálogo offline sem cache.
  /// </summary>
  [Fact]
  public async Task GetLiturgyAsync_uses_offline_catalog_when_api_fails()
  {
    var service = CreateService(new AlwaysFailHandler(), new NullLiturgyDayCache());
    var date = new DateOnly(2026, 6, 7);

    var result = await service.GetLiturgyAsync(date, refresh: false, "primeira", isSelectedDateToday: true, CancellationToken.None);

    Assert.False(result.FromApi);
    Assert.Equal(ContentOriginKind.CatalogoOffline, result.Screen.Origin);
  }

  /// <summary>
  /// Falha de rede reexibe cache ao vivo com selo CNBB.
  /// </summary>
  [Fact]
  public async Task GetLiturgyAsync_uses_live_cache_when_api_fails()
  {
    var cache = new InMemoryLiturgyDayCache();
    var api = new LiturgApiClient(
      new HttpClient(new StaticJsonHandler(LiveJson)) { BaseAddress = new Uri("http://localhost:5001/") },
      Config());
    var content = new LiturgContentService(api, cache);
    var date = new DateOnly(2026, 6, 7);
    await content.GetLiturgyAsync(date, refresh: false, "primeira", isSelectedDateToday: true, CancellationToken.None);

    var service = CreateService(new AlwaysFailHandler(), cache);
    var result = await service.GetLiturgyAsync(date, refresh: false, "primeira", isSelectedDateToday: true, CancellationToken.None);

    Assert.False(result.FromApi);
    Assert.Equal(ContentOriginKind.AoVivo, result.Screen.Origin);
  }

  /// <summary>
  /// Resposta ao vivo mantém selo CNBB e grava cache.
  /// </summary>
  [Fact]
  public async Task GetLiturgyAsync_uses_api_when_success()
  {
    var cache = new InMemoryLiturgyDayCache();
    var service = CreateService(new StaticJsonHandler(LiveJson), cache);

    var result = await service.GetLiturgyAsync(
      new DateOnly(2026, 6, 7),
      refresh: false,
      "primeira",
      isSelectedDateToday: true,
      CancellationToken.None);

    Assert.True(result.FromApi);
    Assert.Equal(ContentOriginKind.AoVivo, result.Screen.Origin);

    var cached = await cache.TryGetLiveAsync(new DateOnly(2026, 6, 7), CancellationToken.None);
    Assert.NotNull(cached);
  }

  private static LiturgContentService CreateService(HttpMessageHandler handler, ILiturgyDayCache cache)
  {
    var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5001/") };
    return new LiturgContentService(new LiturgApiClient(http, Config()), cache);
  }

  private static IConfiguration Config() =>
    new ConfigurationBuilder().AddInMemoryCollection(
      new Dictionary<string, string?> { ["Api:BaseUrl"] = "http://localhost:5001" }).Build();

  private sealed class AlwaysFailHandler : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(
      HttpRequestMessage request,
      CancellationToken cancellationToken) =>
      Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
  }

  private sealed class StaticJsonHandler(string json) : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(
      HttpRequestMessage request,
      CancellationToken cancellationToken) =>
      Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
      });
  }
}