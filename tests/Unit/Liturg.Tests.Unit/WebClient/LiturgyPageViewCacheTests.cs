using System.Net;
using Microsoft.Extensions.Configuration;
using Bunit;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Liturg.Client.Shared.Pages;
using Liturg.Client.Shared.Services;
using Liturg.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Cache antecipado e evita GET redundante na liturgia.
/// </summary>
public sealed class LiturgyPageViewCacheTests
{
  private static readonly string LiveJson = """
    {
      "dateKey": "2026-06-07",
      "formattedDate": "7 de junho de 2026",
      "dayOfWeekLabel": "Domingo",
      "celebrationTitle": "Celebração em cache",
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
  /// Com cache e API pendente, a celebração aparece sem aguardar o HTTP.
  /// </summary>
  [Fact]
  public async Task Cached_day_renders_before_slow_api()
  {
    var cache = new InMemoryLiturgyDayCache();
    await cache.SaveLiveAsync(SampleJson(), CancellationToken.None);

    var handler = new PendingHandler();
    using var ctx = CreateContext(cache, handler, new DateOnly(2026, 6, 7));
    var cut = ctx.Render<LiturgyPageView>(p => p.Add(c => c.Date, "2026-06-07"));

    cut.WaitForAssertion(() =>
      Assert.Contains("Celebração em cache", cut.Markup, StringComparison.Ordinal));
  }

  /// <summary>
  /// Trocar aba não dispara novo GET.
  /// </summary>
  [Fact]
  public async Task Tab_change_does_not_trigger_second_get()
  {
    var cache = new InMemoryLiturgyDayCache();
    var counter = new RequestCounter();
    var handler = new CountingLiturgyHandler(counter, LiveJson);

    using var ctx = CreateContext(cache, handler, new DateOnly(2026, 6, 7));
    var cut = ctx.Render<LiturgyPageView>(p => p.Add(c => c.Date, "2026-06-07"));

    cut.WaitForAssertion(() => Assert.Contains("Celebração em cache", cut.Markup, StringComparison.Ordinal));
    var afterLoad = counter.LiturgyGetCount;

    await cut.InvokeAsync(() => cut.Find("[data-tab-id='salmo']").Click());

    Assert.Equal(afterLoad, counter.LiturgyGetCount);
    Assert.Contains("liturgy-tab-selected", cut.Find("[data-tab-id='salmo']").ClassList);
  }

  /// <summary>
  /// Avançar o dia não antecipa GET; a rota dispara uma carga só.
  /// </summary>
  [Fact]
  public async Task Navigate_day_issues_single_additional_get()
  {
    var cache = new InMemoryLiturgyDayCache();
    var counter = new RequestCounter();
    var handler = new CountingLiturgyHandler(counter, LiveJson);

    using var ctx = CreateContext(cache, handler, new DateOnly(2026, 6, 7));
    var cut = ctx.Render<LiturgyPageView>(p => p.Add(c => c.Date, "2026-06-07"));
    cut.WaitForAssertion(() => Assert.Equal(1, counter.LiturgyGetCount));

    await cut.InvokeAsync(() => cut.Find("button[aria-label='Próximo dia']").Click());
    Assert.Equal(1, counter.LiturgyGetCount);

    cut.Render(p => p.Add(c => c.Date, "2026-06-08"));
    cut.WaitForAssertion(() => Assert.Equal(2, counter.LiturgyGetCount));
  }

  private static BunitContext CreateContext(
    ILiturgyDayCache cache,
    HttpMessageHandler handler,
    DateOnly today)
  {
    var ctx = new BunitContext();
    var services = (IServiceCollection)ctx.Services;
    services.AddSingleton<IClock>(new FixedClock(today));
    services.AddSingleton(cache);
    services.AddSingleton<SettingsPanelService>();
    services.AddSingleton<IShareService, NullShareService>();
    services.AddSingleton(_ => new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5001/") });
    services.AddSingleton(sp => new LiturgApiClient(sp.GetRequiredService<HttpClient>(), Config()));
    services.AddSingleton<LiturgContentService>();
    ctx.JSInterop.Mode = JSRuntimeMode.Loose;
    return ctx;
  }

  private static IConfiguration Config() =>
    new ConfigurationBuilder().AddInMemoryCollection(
      new Dictionary<string, string?> { ["Api:BaseUrl"] = "http://localhost:5001" }).Build();

  private static LiturgyDayJson SampleJson() =>
    new(
      "2026-06-07",
      "7 de junho de 2026",
      "Domingo",
      "Celebração em cache",
      new LiturgyColorJson("Verde", "#2A6647"),
      new LiturgyReadingJson("Gn 1", "Título", "Texto 1"),
      new LiturgyPsalmJson("Sl 23", "R.", "Salmo"),
      null,
      new LiturgyReadingJson("Jo 3", "Ev", "Evangelho"),
      new LiturgyPrayersJson("", "Coleta", "", "", ""),
      "",
      "AoVivo");

  private sealed class FixedClock(DateOnly today) : IClock
  {
    public DateOnly Today => today;
  }

  private sealed class NullShareService : IShareService
  {
    public Task ShareLiturgyAsync(string text) => Task.CompletedTask;

    public Task SharePrayerAsync(string title, string text) => Task.CompletedTask;
  }

  private sealed class RequestCounter
  {
    public int LiturgyGetCount;
  }

  private sealed class CountingLiturgyHandler(RequestCounter counter, string json) : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(
      HttpRequestMessage request,
      CancellationToken cancellationToken)
    {
      if (request.RequestUri?.AbsolutePath.Contains("/liturgia/", StringComparison.Ordinal) == true)
      {
        Interlocked.Increment(ref counter.LiturgyGetCount);
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
          Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
        });
      }

      return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
    }
  }

  private sealed class PendingHandler : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(
      HttpRequestMessage request,
      CancellationToken cancellationToken)
    {
      var tcs = new TaskCompletionSource<HttpResponseMessage>();
      cancellationToken.Register(() => tcs.TrySetCanceled());
      return tcs.Task;
    }
  }
}