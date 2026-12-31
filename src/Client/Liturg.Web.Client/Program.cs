using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Liturg.SharedKernel;
using Liturg.Web.Client.Services;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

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

builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddScoped<LiturgApiClient>();
builder.Services.AddSingleton<ILiturgyDayCache, LocalStorageLiturgyDayCache>();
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
builder.Services.AddScoped<IBibleChapterCacheStore, LocalStorageBibleChapterCacheStore>();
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
builder.Services.AddSingleton<IAssistantStreamRequestConfigurator, WebAssistantStreamRequestConfigurator>();
builder.Services.AddScoped<ISubscriptionPurchaseClient, WebSubscriptionPurchaseClient>();
builder.Services.AddScoped<IAdSuppressionService, WebAdSuppressionService>();
builder.Services.AddScoped<IAdService, WebAdService>();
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
builder.Services.AddScoped<IAudioPlaybackService, WebAudioPlaybackService>();
builder.Services.AddScoped<AudioPlayerCoordinator>();

await builder.Build().RunAsync();