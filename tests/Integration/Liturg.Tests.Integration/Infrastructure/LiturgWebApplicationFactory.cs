using Liturg.Modules.Liturgy.Application;
using Liturg.Modules.Liturgy.Domain;
using Liturg.Modules.Subscriptions.Domain;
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

  /// <summary>
  /// Segredo de webhook Stripe configurado no ambiente de integração.
  /// </summary>
  public const string IntegrationStripeWebhookSecret = "whsec_integration_test_secret";

  /// <summary>
  /// Estado configurável do verificador de recibos de assinatura nos testes de integração.
  /// </summary>
  public TestSubscriptionReceiptState ReceiptState { get; } = new();

  protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
  {
    builder.UseEnvironment("IntegrationTesting");
    builder.UseSetting("ConnectionStrings:Liturg", _sql.ConnectionString);
    builder.UseSetting("Account:Jwt:SigningKey", "liturg-integration-signing-key-32chars!");
    builder.UseSetting("Account:External:Google:Enabled", "true");
    builder.UseSetting("Account:External:Microsoft:Enabled", "true");
    builder.UseSetting("Account:External:Apple:Enabled", "true");
    builder.UseSetting("Subscriptions:Stripe:Enabled", "true");
    builder.UseSetting("Subscriptions:Stripe:WebhookSecret", IntegrationStripeWebhookSecret);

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

      services.RemoveAll<ISubscriptionReceiptVerifier>();
      services.AddSingleton(ReceiptState);
      services.AddSingleton<ISubscriptionReceiptVerifier, TestSubscriptionReceiptVerifier>();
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

  /// <summary>
  /// Estado configurável da verificação de recibos de assinatura nos testes de integração.
  /// </summary>
  public sealed class TestSubscriptionReceiptState
  {
    /// <summary>
    /// Próximo resultado devolvido pelo verificador falso de recibos.
    /// </summary>
    public Result<VerifiedSubscriptionReceipt> Next { get; set; } =
      Result.Failure<VerifiedSubscriptionReceipt>(SubscriptionErrors.ProviderUnavailable);
  }

  private sealed class TestSubscriptionReceiptVerifier(TestSubscriptionReceiptState state) : ISubscriptionReceiptVerifier
  {
    public Task<Result<VerifiedSubscriptionReceipt>> VerifyAsync(
      SubscriptionProvider provider,
      ReceiptToken receiptToken,
      string? productId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(state.Next);
  }
}