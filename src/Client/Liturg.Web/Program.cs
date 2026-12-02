using Liturg.SharedKernel;
using Liturg.Web.Client;
using Liturg.Web.Client.Services;
using Liturg.Web.Components;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient();
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddScoped<LiturgApiClient>();
builder.Services.AddScoped<LiturgContentService>();
builder.Services.AddScoped<UserPreferencesState>();
builder.Services.AddScoped<RosaryProgressStore>();
builder.Services.AddScoped<ShareService>();
builder.Services.AddScoped<SettingsPanelService>();

builder.Services.AddRazorComponents()
    .AddInteractiveWebAssemblyComponents();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(ClientAssemblyMarker).Assembly);

app.Run();
