using Liturg.Backoffice.Components;
using Liturg.Backoffice.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<IBackofficeClock, BackofficeSystemClock>();
builder.Services.AddScoped<IBackofficeSessionStore, BrowserBackofficeSessionStore>();
builder.Services.AddScoped<BackofficeSessionRefresher>();
builder.Services.AddScoped(sp =>
{
  var config = sp.GetRequiredService<IConfiguration>();
  var session = sp.GetRequiredService<IBackofficeSessionStore>();
  var refresher = sp.GetRequiredService<BackofficeSessionRefresher>();
  var baseUrl = config["Api:BaseUrl"] ?? "http://localhost:5001";
  var handler = new BackofficeAuthenticatedHttpMessageHandler(session, refresher);

  return new HttpClient(handler)
  {
    BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"),
    Timeout = TimeSpan.FromSeconds(30)
  };
});
builder.Services.AddScoped<IBackofficeApiClient, BackofficeApiClient>();
builder.Services.AddScoped<BackofficeSessionService>();
builder.Services.AddScoped<BackofficeDateRangeState>();
builder.Services.AddScoped<BackofficeThemeState>();
builder.Services.AddScoped<IBackofficeFileDownloadService, BrowserFileDownloadService>();

builder.Services.AddRazorComponents()
  .AddInteractiveServerComponents();

var app = builder.Build();

var configuredApiBaseUrl = app.Configuration["Api:BaseUrl"] ?? "http://localhost:5001";
app.Logger.LogInformation("Liturg.Backoffice configurado com Api:BaseUrl = {ApiBaseUrl}", configuredApiBaseUrl);

if (string.Equals(Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER"), "true", StringComparison.OrdinalIgnoreCase)
    && Uri.TryCreate(configuredApiBaseUrl, UriKind.Absolute, out var apiUri)
    && apiUri.IsLoopback)
{
  app.Logger.LogWarning(
    "Api:BaseUrl ({ApiBaseUrl}) aponta para loopback dentro de um container. No Docker Compose, use BACKOFFICE_API_BASE_URL=http://api:8080.",
    configuredApiBaseUrl);
}

if (!app.Environment.IsDevelopment())
{
  app.UseExceptionHandler("/Error", createScopeForErrors: true);
  app.UseHsts();
}

app.Use(async (context, next) =>
{
  context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
  await next();
});

app.UseHttpsRedirection();
app.UseAntiforgery();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapStaticAssets();
app.MapRazorComponents<App>()
  .AddInteractiveServerRenderMode();

app.Run();
