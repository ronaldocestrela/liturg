using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Liturg.SharedKernel;
using Liturg.Web.Client.Services;
using Liturg.Web.Components;
using Liturg.Web.Pwa;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient();
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddScoped<IAccountSessionStore, WebAccountSessionStore>();
builder.Services.AddScoped<AccountSessionRefresher>();
builder.Services.AddScoped(sp =>
{
  var config = sp.GetRequiredService<IConfiguration>();
  var session = sp.GetRequiredService<IAccountSessionStore>();
  var refresher = sp.GetRequiredService<AccountSessionRefresher>();
  var baseUrl = config["Api:BaseUrl"] ?? "http://localhost:5001";
  var handler = new AuthenticatedHttpMessageHandler(session, refresher);
  return new HttpClient(handler)
  {
    BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"),
    Timeout = TimeSpan.FromSeconds(6)
  };
});
builder.Services.AddScoped<LiturgApiClient>();
builder.Services.AddSingleton<ILiturgyDayCache, NullLiturgyDayCache>();
builder.Services.AddScoped<LiturgContentService>();
builder.Services.AddScoped<IUserPreferencesStore, UserPreferencesState>();
builder.Services.AddScoped<IRosaryProgressStore, RosaryProgressStore>();
builder.Services.AddScoped<ShareFeedbackService>();
builder.Services.AddScoped<IShareService, ShareService>();
builder.Services.AddSingleton<IHapticFeedbackService, NullHapticFeedbackService>();
builder.Services.AddScoped<SettingsPanelService>();
builder.Services.AddScoped<IAchievementCelebrationStore, WebAchievementCelebrationStore>();
builder.Services.AddScoped<IFavoritesStore, WebFavoritesStore>();
builder.Services.AddScoped<IRosaryCompletionStore, WebRosaryCompletionStore>();
builder.Services.AddScoped<IDevotionalActivityStore, WebDevotionalActivityStore>();
builder.Services.AddScoped<IPendingAccountActionStore, WebPendingAccountActionStore>();
builder.Services.AddScoped<IExternalAuthProviderClient, WebExternalAuthProviderClient>();
builder.Services.AddScoped<AccountApiClient>();
builder.Services.AddScoped<AccountSyncService>();
builder.Services.AddScoped<AccountSessionService>();
builder.Services.AddScoped<BibleChallengeApiClient>();
builder.Services.AddScoped<IBibleChallengeApiClient>(sp => sp.GetRequiredService<BibleChallengeApiClient>());
builder.Services.AddSingleton<IBibleChapterCacheStore, NullBibleChapterCacheStore>();
builder.Services.AddScoped<BibleChallengeAchievementsStateService>();
builder.Services.AddScoped<AchievementCelebrationService>();
builder.Services.AddScoped<AccountRequiredPromptService>();
builder.Services.AddScoped<BibleChallengeService>();
builder.Services.AddScoped(sp =>
{
  var config = sp.GetRequiredService<IConfiguration>();
  var session = sp.GetRequiredService<IAccountSessionStore>();
  var refresher = sp.GetRequiredService<AccountSessionRefresher>();
  var baseUrl = config["Api:BaseUrl"] ?? "http://localhost:5001";
  var handler = new AuthenticatedHttpMessageHandler(session, refresher);
  return new AssistantStreamHttpClient(new HttpClient(handler)
  {
    BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"),
    Timeout = Timeout.InfiniteTimeSpan
  });
});
builder.Services.AddSingleton<IAssistantStreamRequestConfigurator, NullAssistantStreamRequestConfigurator>();
builder.Services.AddScoped<ISubscriptionPurchaseClient, WebSubscriptionPurchaseClient>();
builder.Services.AddSingleton<IAdSuppressionService, NullAdSuppressionService>();
builder.Services.AddSingleton<IAdService, NullAdService>();
builder.Services.AddScoped<SubscriptionsApiClient>();
builder.Services.AddScoped<SubscriptionStateService>();
builder.Services.AddScoped<AssistantApiClient>();
builder.Services.AddScoped<AssistantChatService>();
builder.Services.AddScoped(sp =>
{
  var config = sp.GetRequiredService<IConfiguration>();
  var session = sp.GetRequiredService<IAccountSessionStore>();
  var refresher = sp.GetRequiredService<AccountSessionRefresher>();
  var baseUrl = config["Api:BaseUrl"] ?? "http://localhost:5001";
  var handler = new AuthenticatedHttpMessageHandler(session, refresher);
  return new AudioHttpClient(new HttpClient(handler)
  {
    BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"),
    Timeout = AudioHttpClient.DefaultTimeout
  });
});
builder.Services.AddScoped<IAudioApiClient, AudioApiClient>();
builder.Services.AddSingleton<IOfflineAudioStore, NullOfflineAudioStore>();
builder.Services.AddSingleton<IOfflineSubscriptionSnapshotStore, NullOfflineSubscriptionSnapshotStore>();
builder.Services.AddSingleton<IAudioPlaybackService, NullAudioPlaybackService>();
builder.Services.AddScoped<AudioPlayerCoordinator>();

builder.Services.AddRazorComponents()
    .AddInteractiveWebAssemblyComponents();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.Use(async (context, next) =>
{
  if (HttpMethods.IsGet(context.Request.Method)
      && context.Request.Path.Equals("/service-worker.js", StringComparison.OrdinalIgnoreCase))
  {
    var webRoot = app.Environment.WebRootPath
      ?? throw new InvalidOperationException("WebRootPath não configurado.");
    var endpointsFile = Path.Combine(
      Path.GetDirectoryName(typeof(Program).Assembly.Location)!,
      "Liturg.Web.staticwebassets.endpoints.json");

    var script = ServiceWorkerComposer.ComposeFromPublishedAssets(webRoot, endpointsFile);
    context.Response.ContentType = "text/javascript";
    context.Response.Headers.CacheControl = "no-cache";
    await context.Response.WriteAsync(script);
    return;
  }

  await next();
});

app.MapGet("/sitemap.xml", (HttpContext context, IConfiguration configuration) =>
{
  var xml = SitemapBuilder.BuildXml(
    configuration["Site:PublicUrl"],
    context.Request.Scheme,
    context.Request.Host.HasValue ? context.Request.Host.Value : null);
  context.Response.Headers.CacheControl = "public, max-age=3600";
  return Results.Content(xml, "application/xml; charset=utf-8");
});

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(Liturg.Web.Client.ClientAssemblyMarker).Assembly);

app.Run();