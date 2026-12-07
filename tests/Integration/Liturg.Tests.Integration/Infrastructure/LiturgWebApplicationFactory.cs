using Liturg.Modules.Liturgy.Application;
using Liturg.Modules.Liturgy.Domain;
using Liturg.SharedKernel;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Liturg.Tests.Integration.Infrastructure;

/// <summary>
/// Fábrica do host com SQL e substituições opcionais de integração externa.
/// </summary>
public sealed class LiturgWebApplicationFactory : WebApplicationFactory<Program>
{
  private readonly SqlServerFixture _sql;
  private readonly int? _permitLimitOverride;
  private readonly IReadOnlyDictionary<string, string?>? _settingsOverrides;

  public LiturgWebApplicationFactory(
    SqlServerFixture sql,
    int? permitLimitOverride = null,
    IReadOnlyDictionary<string, string?>? settingsOverrides = null)
  {
    _sql = sql;
    _permitLimitOverride = permitLimitOverride;
    _settingsOverrides = settingsOverrides;
  }

  public TestLiveLiturgyState LiveState { get; } = new();

  protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
  {
    builder.UseEnvironment("IntegrationTesting");
    builder.UseSetting("ConnectionStrings:Liturg", _sql.ConnectionString);
    builder.UseSetting("Account:Jwt:SigningKey", "liturg-integration-signing-key-32chars!");
    builder.UseSetting("Account:External:Google:Enabled", "true");
    builder.UseSetting("Account:External:Microsoft:Enabled", "true");
    builder.UseSetting("Account:External:Apple:Enabled", "true");

    if (_permitLimitOverride is not null)
    {
      builder.UseSetting("RateLimiting:PermitLimit", _permitLimitOverride.Value.ToString());
    }

    if (_settingsOverrides is not null)
    {
      foreach (var (key, value) in _settingsOverrides)
      {
        builder.UseSetting(key, value);
      }
    }

    builder.ConfigureServices(services =>
    {
      services.RemoveAll<ILiveLiturgyGateway>();
      services.AddSingleton(LiveState);
      services.AddSingleton<ILiveLiturgyGateway, TestLiveLiturgyGateway>();
    });
  }

  /// <summary>
  /// Estado configurável da fonte ao vivo nos testes.
  /// </summary>
  public sealed class TestLiveLiturgyState
  {
    /// <summary>
    /// Próximo resultado devolvido pelo gateway falso.
    /// </summary>
    public Result<LiveLiturgyPayload> Next { get; set; } = Result.Failure<LiveLiturgyPayload>(
      new Error("liturgy.not_configured", "não configurado", ErrorType.ExternalFailure));
  }

  private sealed class TestLiveLiturgyGateway(TestLiveLiturgyState state) : ILiveLiturgyGateway
  {
    public Task<Result<LiveLiturgyPayload>> FetchAsync(DateOnly date, CancellationToken cancellationToken) =>
      Task.FromResult(state.Next);
  }
}