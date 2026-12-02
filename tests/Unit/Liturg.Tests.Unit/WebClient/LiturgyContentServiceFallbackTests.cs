using System.Net;
using Liturg.UI.Razor.Models;
using Liturg.Web.Client.ApiContracts;
using Liturg.Web.Client.Services;
using Microsoft.Extensions.Configuration;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Política online/offline do conteúdo no cliente.
/// </summary>
public sealed class LiturgyContentServiceFallbackTests
{
  /// <summary>
  /// Falha de rede aciona catálogo offline.
  /// </summary>
  [Fact]
  public async Task GetLiturgyAsync_uses_offline_catalog_when_api_fails()
  {
    var handler = new AlwaysFailHandler();
    var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5001/") };
    var config = new ConfigurationBuilder().AddInMemoryCollection(
      new Dictionary<string, string?> { ["Api:BaseUrl"] = "http://localhost:5001" }).Build();

    var api = new LiturgApiClient(http, config);
    var service = new LiturgContentService(api);
    var date = new DateOnly(2026, 6, 7);

    var result = await service.GetLiturgyAsync(date, refresh: false, "primeira", CancellationToken.None);

    Assert.False(result.FromApi);
    Assert.Equal(ContentOriginKind.CatalogoOffline, result.Screen.Origin);
  }

  /// <summary>
  /// Resposta ao vivo mantém selo CNBB.
  /// </summary>
  [Fact]
  public async Task GetLiturgyAsync_uses_api_when_success()
  {
    var json = """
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

    var handler = new StaticJsonHandler(json);
    var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5001/") };
    var config = new ConfigurationBuilder().AddInMemoryCollection(
      new Dictionary<string, string?> { ["Api:BaseUrl"] = "http://localhost:5001" }).Build();

    var api = new LiturgApiClient(http, config);
    var service = new LiturgContentService(api);

    var result = await service.GetLiturgyAsync(
      new DateOnly(2026, 6, 7),
      refresh: false,
      "primeira",
      CancellationToken.None);

    Assert.True(result.FromApi);
    Assert.Equal(ContentOriginKind.AoVivo, result.Screen.Origin);
  }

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