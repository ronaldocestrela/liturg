using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Liturg.SharedKernel;
using Liturg.Web.Client.Services;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.Services.AddScoped(_ => new HttpClient());
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddScoped<LiturgApiClient>();
builder.Services.AddSingleton<ILiturgyDayCache, NullLiturgyDayCache>();
builder.Services.AddScoped<LiturgContentService>();
builder.Services.AddScoped<IUserPreferencesStore, UserPreferencesState>();
builder.Services.AddScoped<IRosaryProgressStore, RosaryProgressStore>();
builder.Services.AddScoped<IShareService, ShareService>();
builder.Services.AddSingleton<IHapticFeedbackService, NullHapticFeedbackService>();
builder.Services.AddScoped<SettingsPanelService>();

await builder.Build().RunAsync();