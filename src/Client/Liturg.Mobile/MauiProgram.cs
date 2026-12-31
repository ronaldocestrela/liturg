using Liturg.Client.Device.Storage;
using Liturg.Client.Shared;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Liturg.Mobile.Services;
using Liturg.SharedKernel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Liturg.Mobile;

/// <summary>
/// Ponto de entrada do host MAUI Blazor Hybrid.
/// </summary>
public static class MauiProgram
{
  /// <summary>
  /// Configura e constrói o aplicativo MAUI.
  /// </summary>
  public static MauiApp CreateMauiApp()
  {
    var builder = MauiApp.CreateBuilder();
    builder
      .UseMauiApp<App>()
      .ConfigureFonts(fonts =>
      {
        fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
      });

    builder.Services.AddMauiBlazorWebView();

    var dbPath = Path.Combine(FileSystem.AppDataDirectory, "liturg.db");
    builder.Services.AddSingleton(new LiturgSqliteDatabase(dbPath));
    builder.Services.AddSingleton<ILiturgyDayCache, SqliteLiturgyDayCache>();
    builder.Services.AddSingleton<IUserPreferencesStore, SqliteUserPreferencesStore>();
    builder.Services.AddSingleton<IRosaryProgressStore, SqliteRosaryProgressStore>();
    builder.Services.AddSingleton<IFavoritesStore, SqliteFavoritesStore>();
    builder.Services.AddSingleton<IRosaryCompletionStore, SqliteRosaryCompletionStore>();
    builder.Services.AddSingleton<IDevotionalActivityStore, SqliteDevotionalActivityStore>();
    builder.Services.AddSingleton<IPendingAccountActionStore, InMemoryPendingAccountActionStore>();
    builder.Services.AddSingleton<IAchievementCelebrationStore, SqliteAchievementCelebrationStore>();
    builder.Services.AddSingleton<IAccountSessionStore, SqliteAccountSessionStore>();

    builder.Services.AddSingleton<IClock, SystemClock>();
    builder.Services.AddSingleton<SettingsPanelService>();
    builder.Services.AddSingleton<AchievementCelebrationService>();
    builder.Services.AddSingleton<ShareFeedbackService>();
    builder.Services.AddSingleton<AccountRequiredPromptService>();
    builder.Services.AddSingleton<IShareService, MauiShareService>();
    builder.Services.AddSingleton<IHapticFeedbackService, MauiHapticFeedbackService>();

#if DEBUG
    var apiBaseUrl = DeviceInfo.Platform == DevicePlatform.Android
      ? "http://10.0.2.2:5001"
      : "http://127.0.0.1:5001";
#else
    const string apiBaseUrl = "https://localhost:7134";
#endif

    IConfiguration configuration = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = apiBaseUrl })
      .Build();
    builder.Services.AddSingleton(configuration);
    builder.Services.AddSingleton<AccountSessionRefresher>();

    builder.Services.AddSingleton(sp =>
    {
      var innerHandler = new HttpClientHandler();
#if DEBUG
      innerHandler.ServerCertificateCustomValidationCallback = static (_, _, _, _) => true;
#endif
      var session = sp.GetRequiredService<IAccountSessionStore>();
      var refresher = sp.GetRequiredService<AccountSessionRefresher>();
      var handler = new AuthenticatedHttpMessageHandler(session, refresher, innerHandler);
      var client = new HttpClient(handler)
      {
        BaseAddress = new Uri(apiBaseUrl.TrimEnd('/') + "/"),
        Timeout = TimeSpan.FromSeconds(6)
      };
      return client;
    });

    builder.Services.AddSingleton<LiturgApiClient>();
    builder.Services.AddSingleton<LiturgContentService>();
    builder.Services.AddSingleton<IExternalAuthProviderClient, MauiExternalAuthProviderClient>();
    builder.Services.AddSingleton<AccountApiClient>();
    builder.Services.AddSingleton<AccountSyncService>();
    builder.Services.AddSingleton<AccountSessionService>();
    builder.Services.AddSingleton<BibleChallengeApiClient>();
    builder.Services.AddSingleton<IBibleChallengeApiClient>(sp => sp.GetRequiredService<BibleChallengeApiClient>());
    builder.Services.AddSingleton<IBibleChapterCacheStore>(sp =>
      new SqliteBibleChapterCacheStore(sp.GetRequiredService<LiturgSqliteDatabase>()));
    builder.Services.AddSingleton<BibleChallengeAchievementsStateService>();
    builder.Services.AddSingleton<BibleChallengeService>();
    builder.Services.AddSingleton(sp =>
    {
      var innerHandler = new HttpClientHandler();
#if DEBUG
      innerHandler.ServerCertificateCustomValidationCallback = static (_, _, _, _) => true;
#endif
      var session = sp.GetRequiredService<IAccountSessionStore>();
      var refresher = sp.GetRequiredService<AccountSessionRefresher>();
      var handler = new AuthenticatedHttpMessageHandler(session, refresher, innerHandler);
      return new AssistantStreamHttpClient(new HttpClient(handler)
      {
        BaseAddress = new Uri(apiBaseUrl.TrimEnd('/') + "/"),
        Timeout = Timeout.InfiniteTimeSpan
      });
    });
    builder.Services.AddSingleton<IAssistantStreamRequestConfigurator, NullAssistantStreamRequestConfigurator>();
    builder.Services.AddSingleton<INativeStoreBillingBridge, NullNativeStoreBillingBridge>();
    builder.Services.AddSingleton<ISubscriptionPurchaseClient, MauiSubscriptionPurchaseClient>();
    builder.Services.AddSingleton<IAdSuppressionService, NullAdSuppressionService>();
    builder.Services.AddSingleton<IAdService, NullAdService>();
    builder.Services.AddSingleton<IOfflineSubscriptionSnapshotStore, MauiSecureSubscriptionSnapshotStore>();
    builder.Services.AddSingleton<SubscriptionsApiClient>();
    builder.Services.AddSingleton<SubscriptionStateService>();
    builder.Services.AddSingleton<AssistantApiClient>();
    builder.Services.AddSingleton<AssistantChatService>();
    builder.Services.AddSingleton(sp =>
    {
      var innerHandler = new HttpClientHandler();
#if DEBUG
      innerHandler.ServerCertificateCustomValidationCallback = static (_, _, _, _) => true;
#endif
      var session = sp.GetRequiredService<IAccountSessionStore>();
      var refresher = sp.GetRequiredService<AccountSessionRefresher>();
      var handler = new AuthenticatedHttpMessageHandler(session, refresher, innerHandler);
      return new AudioHttpClient(new HttpClient(handler)
      {
        BaseAddress = new Uri(apiBaseUrl.TrimEnd('/') + "/"),
        Timeout = AudioHttpClient.DefaultTimeout
      });
    });
    builder.Services.AddSingleton(_ =>
    {
      var handler = new HttpClientHandler();
#if DEBUG
      handler.ServerCertificateCustomValidationCallback = static (_, _, _, _) => true;
#endif
      return new AudioDownloadHttpClient(new HttpClient(handler)
      {
        Timeout = AudioDownloadHttpClient.DefaultTimeout
      });
    });
    builder.Services.AddSingleton<IOfflineAudioStore>(sp =>
      new SqliteOfflineAudioStore(
        sp.GetRequiredService<LiturgSqliteDatabase>(),
        Path.Combine(FileSystem.AppDataDirectory, "audio_cache")));
    builder.Services.AddSingleton<IAudioApiClient, AudioApiClient>();
#if ANDROID
    builder.Services.AddSingleton<INativeAudioPlatformPlayer, Platforms.Android.Audio.AndroidNativeAudioPlayer>();
#elif IOS || MACCATALYST
    builder.Services.AddSingleton<INativeAudioPlatformPlayer, Platforms.iOS.Audio.IosNativeAudioPlayer>();
#else
    builder.Services.AddSingleton<INativeAudioPlatformPlayer, FallbackNativeAudioPlayer>();
#endif
    builder.Services.AddSingleton<IAudioPlaybackService, NativeAudioPlaybackService>();
    builder.Services.AddSingleton<OfflineAudioDownloadManager>();
    builder.Services.AddSingleton<AudioPlayerCoordinator>();

#if DEBUG
    builder.Services.AddBlazorWebViewDeveloperTools();
    builder.Logging.AddDebug();
#endif

    return builder.Build();
  }
}