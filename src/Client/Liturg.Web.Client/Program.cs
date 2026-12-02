using Liturg.SharedKernel;
using Liturg.Web.Client.Services;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.Services.AddScoped(_ => new HttpClient());
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddScoped<LiturgApiClient>();
builder.Services.AddScoped<LiturgContentService>();
builder.Services.AddScoped<UserPreferencesState>();
builder.Services.AddScoped<RosaryProgressStore>();
builder.Services.AddScoped<ShareService>();
builder.Services.AddScoped<SettingsPanelService>();

await builder.Build().RunAsync();