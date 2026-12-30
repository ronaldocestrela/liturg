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
    services.AddSingleton<IDevotionalActivityStore, InMemoryActivityStore>();
    services.AddSingleton<IAccountSessionStore, NullAccountSessionStore>();
    services.AddSingleton<IFavoritesStore, NullFavoritesStore>();
    services.AddSingleton<IUserPreferencesStore, NullPreferencesStore>();
    services.AddSingleton<IRosaryCompletionStore, NullCompletionsStore>();
    services.AddSingleton(sp => new AccountApiClient(
      sp.GetRequiredService<HttpClient>(),
      Config(),
      sp.GetRequiredService<IAccountSessionStore>()));
    services.AddSingleton<AccountSyncService>();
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

    public Task ShareTextAsync(string title, string text) => Task.CompletedTask;
  }

  private sealed class InMemoryActivityStore : IDevotionalActivityStore
  {
    private readonly List<LocalDevotionalActivity> _entries = [];
    public long Version => 0;
    public IReadOnlyList<LocalDevotionalActivity> Entries => _entries;
    public Task LoadAsync() => Task.CompletedTask;
    public Task AddAsync(LocalDevotionalActivity entry)
    {
      _entries.Add(entry);
      return Task.CompletedTask;
    }
    public Task MergeRemoteAsync(long version, IReadOnlyList<LocalDevotionalActivity> remoteEntries) => Task.CompletedTask;
  }

  private sealed class NullAccountSessionStore : IAccountSessionStore
  {
    public bool IsAuthenticated => false;
    public string? AccessToken => null;
    public string? RefreshToken => null;
    public string? Email => null;
    public string? DisplayName => null;
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveSessionAsync(string accessToken, string refreshToken, string email, string displayName) => Task.CompletedTask;
    public Task UpdateAccessAsync(string accessToken, string refreshToken) => Task.CompletedTask;
    public Task ClearAsync() => Task.CompletedTask;
  }

  private sealed class NullFavoritesStore : IFavoritesStore
  {
    public long Version => 0;
    public IReadOnlyList<string> PrayerIds => [];
    public DateOnly? MilestoneReachedDate => null;
    public Task LoadAsync() => Task.CompletedTask;
    public bool IsFavorite(string prayerId) => false;
    public Task ToggleAsync(string prayerId) => Task.CompletedTask;
    public Task ApplyRemoteAsync(long version, IReadOnlyList<string> prayerIds) => Task.CompletedTask;
    public Task SetVersionAsync(long version) => Task.CompletedTask;
  }

  private sealed class NullPreferencesStore : IUserPreferencesStore
  {
    public decimal ReadingScale => 1.0m;
    public Liturg.UI.Razor.Theme.LiturgAppearance Appearance => Liturg.UI.Razor.Theme.LiturgAppearance.Pergaminho;
    public bool HapticsEnabled => false;
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveAsync(decimal readingScale, Liturg.UI.Razor.Theme.LiturgAppearance appearance, bool hapticsEnabled) => Task.CompletedTask;
  }

  private sealed class NullCompletionsStore : IRosaryCompletionStore
  {
    public long Version => 0;
    public IReadOnlyList<LocalRosaryCompletion> Entries => [];
    public Task LoadAsync() => Task.CompletedTask;
    public Task AddAsync(LocalRosaryCompletion entry) => Task.CompletedTask;
    public Task MergeRemoteAsync(long version, IReadOnlyList<LocalRosaryCompletion> remoteEntries) => Task.CompletedTask;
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