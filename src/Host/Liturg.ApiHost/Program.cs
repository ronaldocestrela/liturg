using System.IO.Compression;
using System.Threading.RateLimiting;
using Liturg.ApiHost;
using Microsoft.AspNetCore.ResponseCompression;
using Liturg.Modules.Liturgy.Api;
using Liturg.Modules.Liturgy.Infrastructure;
using Liturg.Modules.Account.Api;
using Liturg.Modules.Account.Infrastructure;
using Liturg.Modules.Account.Infrastructure.Identity;
using Liturg.Modules.Account.Infrastructure.Security;
using Liturg.Modules.Assistant.Api;
using Liturg.Modules.Assistant.Infrastructure;
using Liturg.Modules.Assistant.Infrastructure.Ai;
using Liturg.Modules.Audio.Api;
using Liturg.Modules.Audio.Infrastructure;
using Liturg.Modules.Audio.Infrastructure.Options;
using Liturg.Modules.Backoffice.Api;
using Liturg.Modules.Backoffice.Application;
using Liturg.Modules.Backoffice.Infrastructure;
using Liturg.Modules.Backoffice.Infrastructure.Security;
using Liturg.Modules.Bible.Api;
using Liturg.Modules.Bible.Infrastructure;
using Liturg.Modules.Prayers.Api;
using Liturg.Modules.Prayers.Infrastructure;
using Liturg.Modules.Rosary.Api;
using Liturg.Modules.Rosary.Infrastructure;
using Liturg.Modules.Subscriptions.Api;
using Liturg.Modules.Subscriptions.Infrastructure;
using Liturg.Modules.Subscriptions.Infrastructure.Providers;
using Microsoft.AspNetCore.RateLimiting;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

if (!builder.Environment.IsEnvironment("IntegrationTesting"))
{
  builder.Configuration.AddAccountDotEnv(builder.Environment.ContentRootPath);
  builder.Configuration.AddSubscriptionsDotEnv(builder.Environment.ContentRootPath);
  builder.Configuration.AddAssistantDotEnv(builder.Environment.ContentRootPath);
  builder.Configuration.AddBackofficeDotEnv(builder.Environment.ContentRootPath);
  builder.Configuration.AddAudioDotEnv(builder.Environment.ContentRootPath);
}

builder.Services.AddOpenApi("v1", options =>
{
  options.AddDocumentTransformer((document, _, _) =>
  {
    document.Info.Title = "LITURG API";
    document.Info.Version = "v1";
    document.Info.Description =
      "API do monólito modular LITURG para Liturgia Diária, Santo Terço, Orações Tradicionais, Conta, Assinaturas, Assistente Bíblico e Catequético, Desafio da Bíblia em 1 Ano e Narração em Áudio (TTS).";
    return Task.CompletedTask;
  });
});

var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
var backofficeCorsOrigins = builder.Configuration.GetSection("Cors:BackofficeAllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
{
  options.AddPolicy(
    "LiturgWeb",
    policy =>
    {
      if (corsOrigins.Length > 0)
      {
        policy.WithOrigins(corsOrigins);
      }

      policy.AllowAnyHeader().AllowAnyMethod();
    });

  options.AddPolicy(
    BackofficeAuthConstants.CorsPolicyName,
    policy =>
    {
      if (backofficeCorsOrigins.Length > 0)
      {
        policy.WithOrigins(backofficeCorsOrigins);
      }

      policy.AllowAnyHeader().AllowAnyMethod();
    });
});

var permitLimit = builder.Configuration.GetValue("RateLimiting:PermitLimit", 60);
var authenticatedPermitLimit = builder.Configuration.GetValue("RateLimiting:AuthenticatedPermitLimit", 60);
var assistantPermitLimit = builder.Configuration.GetValue("RateLimiting:AssistantPermitLimit", 15);
var backofficePermitLimit = builder.Configuration.GetValue("RateLimiting:BackofficePermitLimit", 120);
var backofficeAuthPermitLimit = builder.Configuration.GetValue("RateLimiting:BackofficeAuthPermitLimit", 10);
builder.Services.AddRateLimiter(options =>
{
  options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
  options.OnRejected = async (context, cancellationToken) =>
  {
    context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
    await context.HttpContext.Response.WriteAsJsonAsync(
      new
      {
        type = "https://tools.ietf.org/html/rfc7231#section-6.5.29",
        title = "Limite de requisições excedido.",
        status = StatusCodes.Status429TooManyRequests,
        code = "rate_limit.exceeded",
        errorType = nameof(Liturg.SharedKernel.ErrorType.RateLimit)
      },
      options: null,
      contentType: "application/problem+json",
      cancellationToken: cancellationToken);
  };

  options.AddPolicy(
    "anonimo",
    httpContext =>
    {
      var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "desconhecido";
      return RateLimitPartition.GetFixedWindowLimiter(
        partitionKey,
        _ => new FixedWindowRateLimiterOptions
        {
          PermitLimit = permitLimit,
          Window = TimeSpan.FromMinutes(1),
          QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
          QueueLimit = 0,
          AutoReplenishment = true
        });
    });

  options.AddPolicy(
    "credencial",
    httpContext =>
    {
      var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "desconhecido";
      return RateLimitPartition.GetFixedWindowLimiter(
        partitionKey,
        _ => new FixedWindowRateLimiterOptions
        {
          PermitLimit = 10,
          Window = TimeSpan.FromMinutes(1),
          QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
          QueueLimit = 0,
          AutoReplenishment = true
        });
    });

  options.AddPolicy(
    "autenticado",
    httpContext =>
    {
      var userId = httpContext.User.FindFirst("sub")?.Value
        ?? httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
        ?? httpContext.Connection.RemoteIpAddress?.ToString()
        ?? "desconhecido";
      return RateLimitPartition.GetFixedWindowLimiter(
        userId,
        _ => new FixedWindowRateLimiterOptions
        {
          PermitLimit = authenticatedPermitLimit,
          Window = TimeSpan.FromMinutes(1),
          QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
          QueueLimit = 0,
          AutoReplenishment = true
        });
    });

  options.AddPolicy(
    "assistente",
    httpContext =>
    {
      var userId = httpContext.User.FindFirst("sub")?.Value
        ?? httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
        ?? httpContext.Connection.RemoteIpAddress?.ToString()
        ?? "desconhecido";
      return RateLimitPartition.GetFixedWindowLimiter(
        userId,
        _ => new FixedWindowRateLimiterOptions
        {
          PermitLimit = assistantPermitLimit,
          Window = TimeSpan.FromMinutes(1),
          QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
          QueueLimit = 0,
          AutoReplenishment = true
        });
    });

  options.AddPolicy(
    "webhook",
    httpContext =>
    {
      var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "desconhecido";
      return RateLimitPartition.GetFixedWindowLimiter(
        partitionKey,
        _ => new FixedWindowRateLimiterOptions
        {
          PermitLimit = 60,
          Window = TimeSpan.FromMinutes(1),
          QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
          QueueLimit = 0,
          AutoReplenishment = true
        });
    });

  options.AddPolicy(
    BackofficeAuthConstants.RateLimitPolicyName,
    httpContext =>
    {
      var operatorId = httpContext.User.FindFirst("sub")?.Value
        ?? httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
        ?? httpContext.Connection.RemoteIpAddress?.ToString()
        ?? "desconhecido";
      return RateLimitPartition.GetFixedWindowLimiter(
        $"bo:{operatorId}",
        _ => new FixedWindowRateLimiterOptions
        {
          PermitLimit = backofficePermitLimit,
          Window = TimeSpan.FromMinutes(1),
          QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
          QueueLimit = 0,
          AutoReplenishment = true
        });
    });

  options.AddPolicy(
    BackofficeAuthConstants.AuthRateLimitPolicyName,
    httpContext =>
    {
      var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "desconhecido";
      return RateLimitPartition.GetFixedWindowLimiter(
        $"bo-auth:{partitionKey}",
        _ => new FixedWindowRateLimiterOptions
        {
          PermitLimit = backofficeAuthPermitLimit,
          Window = TimeSpan.FromMinutes(1),
          QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
          QueueLimit = 0,
          AutoReplenishment = true
        });
    });
});

builder.Services.AddResponseCompression(options =>
{
  options.EnableForHttps = true;
  options.Providers.Add<BrotliCompressionProvider>();
  options.Providers.Add<GzipCompressionProvider>();
  options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(
    ["application/json", "application/problem+json"]);
});

builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
  options.Level = CompressionLevel.Fastest);

builder.Services.Configure<GzipCompressionProviderOptions>(options =>
  options.Level = CompressionLevel.Fastest);

builder.Services.AddAccountAuthentication(builder.Configuration); // Liturg.ApiHost
builder.Services.AddLiturgyInfrastructure(builder.Configuration);
builder.Services.AddRosaryInfrastructure(builder.Configuration);
builder.Services.AddPrayersInfrastructure(builder.Configuration);
builder.Services.AddAccountInfrastructure(builder.Configuration);
builder.Services.AddSubscriptionsInfrastructure(builder.Configuration);
builder.Services.AddAssistantInfrastructure(builder.Configuration);
builder.Services.AddBackofficeInfrastructure(builder.Configuration);
builder.Services.AddBibleInfrastructure(builder.Configuration);
builder.Services.AddAudioInfrastructure(builder.Configuration);
builder.Services.AddAudioBackgroundWorkers();

var app = builder.Build();

await app.ApplyModuleMigrationsAsync();
await app.SeedBackofficeBootstrapAdminAsync();

app.UseResponseCompression();
app.UseCors("LiturgWeb");
app.UseAuthentication();
app.UseAccountStatusEnforcement();
app.UseAuthorization();
app.UseRateLimiter();

app.MapGet(
    "/health",
    () => Results.Ok(new { status = "ok" }))
  .WithName("Health")
  .WithSummary("Indica se o processo da API está ativo")
  .WithDescription("Não consulta o banco; útil para o cliente decidir tentar a rede.");

app.MapLiturgyEndpoints();
app.MapRosaryEndpoints();
app.MapPrayersEndpoints();
app.MapAccountEndpoints();
app.MapSubscriptionsEndpoints();
app.MapAssistantEndpoints();
app.MapBackofficeEndpoints();
app.MapBibleEndpoints();
app.MapAudioEndpoints();

app.MapOpenApi();
app.MapScalarApiReference(options => options.WithTitle("LITURG API"));

app.Run();

/// <summary>
/// Ponto de entrada exposto para testes de integração.
/// </summary>
public partial class Program;