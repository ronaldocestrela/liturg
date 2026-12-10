using System.Diagnostics.Metrics;
using Liturg.Modules.Subscriptions.Application;
using Liturg.Modules.Subscriptions.Application.Observability;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;
using Microsoft.Extensions.Logging.Abstractions;

namespace Liturg.Tests.Unit.Subscriptions;

/// <summary>
/// Testes unitários da observabilidade nativa (<see cref="SubscriptionsTelemetry"/>, meter <c>Liturg.Subscriptions</c>, ADR-0051).
/// </summary>
public sealed class SubscriptionsTelemetryTests
{
  private static readonly DateTimeOffset BaseNow = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

  [Fact]
  public async Task Comandos_de_checkout_verificacao_webhook_portal_e_reconciliacao_emitem_metricas_no_meter_Liturg_Subscriptions()
  {
    using var telemetry = new SubscriptionsTelemetry();
    var measurements = new List<(string Instrument, long Value, Dictionary<string, object?> Tags)>();

    using var listener = new MeterListener();
    listener.InstrumentPublished = (instrument, l) =>
    {
      if (instrument.Meter.Name == SubscriptionsTelemetry.MeterName)
      {
        l.EnableMeasurementEvents(instrument);
      }
    };
    listener.SetMeasurementEventCallback<long>((instrument, measurement, tags, _) =>
    {
      var dict = new Dictionary<string, object?>(StringComparer.Ordinal);
      foreach (var kv in tags)
      {
        dict[kv.Key] = kv.Value;
      }

      measurements.Add((instrument.Name, measurement, dict));
    });
    listener.Start();

    var userId = Guid.NewGuid();
    var clock = new FixedClock(BaseNow);
    var subRepo = new InMemorySubscriptionRepository();
    var customerRepo = new InMemoryBillingCustomerRepository();
    var planCatalog = new StubPlanCatalog();

    // 1. Checkout criado -> liturg.subscriptions.checkout.created
    var checkoutCmd = new CreateSubscriptionCheckoutCommand(
      subRepo,
      customerRepo,
      planCatalog,
      new StubCheckoutGateway(),
      clock,
      telemetry,
      NullLogger<CreateSubscriptionCheckoutCommand>.Instance);

    var checkoutRes = await checkoutCmd.ExecuteAsync(userId, "fiel@liturg.app", "liturg_mensal", "/assistente");
    Assert.True(checkoutRes.IsSuccess);

    // 2. Verificação de recibo (sucesso) -> liturg.subscriptions.checkout.verified (outcome=success)
    var verifyCmd = new VerifyAndSyncStoreReceiptCommand(
      subRepo,
      customerRepo,
      new StubReceiptVerifier(userId),
      clock,
      telemetry,
      NullLogger<VerifyAndSyncStoreReceiptCommand>.Instance);

    var verifyRes = await verifyCmd.ExecuteAsync(userId, SubscriptionProvider.Stripe, "cs_test_obs_1");
    Assert.True(verifyRes.IsSuccess);

    // 3. Portal criado -> liturg.subscriptions.portal.created
    var portalCmd = new CreateCustomerPortalSessionCommand(
      subRepo,
      customerRepo,
      new StubPortalGateway(),
      clock,
      telemetry,
      NullLogger<CreateCustomerPortalSessionCommand>.Instance);

    var portalRes = await portalCmd.ExecuteAsync(userId, "/conta");
    Assert.True(portalRes.IsSuccess);

    // 4. Webhook processado + assinatura inválida -> liturg.subscriptions.webhook.received
    var webhookCmd = new ProcessSubscriptionWebhookCommand(
      subRepo,
      customerRepo,
      new StubWebhookVerifier(userId),
      new StubReconciliationGateway(userId),
      new StubWebhookEnricher(),
      planCatalog,
      clock,
      NullLogger<ProcessSubscriptionWebhookCommand>.Instance,
      telemetry);

    var whOk = await webhookCmd.ExecuteAsync(
      SubscriptionProvider.Stripe,
      "{\"ok\":true}",
      new Dictionary<string, string> { ["Stripe-Signature"] = "valid" });
    Assert.True(whOk.IsSuccess);

    var whBad = await webhookCmd.ExecuteAsync(
      SubscriptionProvider.Stripe,
      "{\"ok\":false}",
      new Dictionary<string, string> { ["Stripe-Signature"] = "invalid" });
    Assert.True(whBad.IsFailure);

    // 5. Reconciliação administrativa -> liturg.subscriptions.reconciled
    var adminSvc = new SubscriptionAdminService(
      subRepo,
      clock,
      customerRepo,
      new StubReconciliationGateway(userId),
      telemetry,
      NullLogger<SubscriptionAdminService>.Instance);

    var reconcileRes = await adminSvc.ReconcileSubscriptionAsync(userId);
    Assert.True(reconcileRes.IsSuccess);

    Assert.Contains(measurements, m =>
      m.Instrument == "liturg.subscriptions.checkout.created"
      && m.Value == 1
      && Equals(m.Tags["provider"], "stripe")
      && Equals(m.Tags["plan_code"], "liturg_mensal"));

    Assert.Contains(measurements, m =>
      m.Instrument == "liturg.subscriptions.checkout.verified"
      && m.Value == 1
      && Equals(m.Tags["provider"], "stripe")
      && Equals(m.Tags["outcome"], "success"));

    Assert.Contains(measurements, m =>
      m.Instrument == "liturg.subscriptions.portal.created"
      && m.Value == 1
      && Equals(m.Tags["provider"], "stripe"));

    Assert.Contains(measurements, m =>
      m.Instrument == "liturg.subscriptions.webhook.received"
      && m.Value == 1
      && Equals(m.Tags["provider"], "stripe")
      && Equals(m.Tags["event_type"], "invoice.paid")
      && Equals(m.Tags["apply_status"], "processed"));

    Assert.Contains(measurements, m =>
      m.Instrument == "liturg.subscriptions.webhook.received"
      && m.Value == 1
      && Equals(m.Tags["provider"], "stripe")
      && Equals(m.Tags["apply_status"], "invalid_signature"));

    Assert.Contains(measurements, m =>
      m.Instrument == "liturg.subscriptions.reconciled"
      && m.Value == 1
      && Equals(m.Tags["provider"], "stripe")
      && Equals(m.Tags["outcome"], "success"));
  }

  private sealed class FixedClock(DateTimeOffset now) : TimeProvider
  {
    public override DateTimeOffset GetUtcNow() => now;
  }

  private sealed class StubPlanCatalog : IPaymentPlanCatalog
  {
    private static readonly SubscriptionPlanOption Monthly = SubscriptionPlanOption.Create(
      PlanCode.Create("liturg_mensal").Value,
      "Mensal",
      SubscriptionBillingInterval.Month,
      1990,
      "BRL",
      0,
      false).Value;

    public bool IsProviderEnabled(SubscriptionProvider provider) => provider == SubscriptionProvider.Stripe;
    public IReadOnlyList<SubscriptionPlanOption> ListEnabledPlans(SubscriptionProvider provider) => [Monthly];

    public Result<ResolvedPaymentPlan> ResolvePlan(SubscriptionProvider provider, PlanCode planCode) =>
      Result.Success(new ResolvedPaymentPlan(Monthly, "price_test_monthly"));

    public PlanCode? ResolvePlanCodeByPriceId(SubscriptionProvider provider, string providerPriceId) => Monthly.PlanCode;
  }

  private sealed class StubCheckoutGateway : IPaymentCheckoutGateway
  {
    public Task<Result<PaymentCheckoutSessionResult>> CreateSubscriptionCheckoutAsync(
      CreateSubscriptionCheckoutRequest request,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(new PaymentCheckoutSessionResult(
        SubscriptionProvider.Stripe,
        "cs_test_obs_1",
        CheckoutSessionUrl.Create("https://checkout.stripe.com/c/pay/cs_test_obs_1").Value,
        ExternalCustomerId.Create("cus_obs_1").Value)));
  }

  private sealed class StubPortalGateway : IPaymentCustomerPortalGateway
  {
    public Task<Result<PaymentCustomerPortalSessionResult>> CreatePortalSessionAsync(
      CreateCustomerPortalSessionRequest request,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(new PaymentCustomerPortalSessionResult(
        SubscriptionProvider.Stripe,
        BillingPortalUrl.Create("https://billing.stripe.com/p/session/bps_obs_1").Value)));
  }

  private sealed class StubReceiptVerifier(Guid expectedUserId) : ISubscriptionReceiptVerifier
  {
    public Task<Result<VerifiedSubscriptionReceipt>> VerifyAsync(
      SubscriptionProvider provider,
      ReceiptToken receiptToken,
      string? productId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(new VerifiedSubscriptionReceipt(
        SubscriptionProvider.Stripe,
        ExternalSubscriptionId.Create("sub_obs_1").Value,
        PlanCode.Create("liturg_mensal").Value,
        SubscriptionStatus.Active,
        BaseNow.AddDays(30),
        ExternalCustomerId.Create("cus_obs_1").Value,
        expectedUserId)));
  }

  private sealed class StubWebhookVerifier(Guid userId) : ISubscriptionWebhookVerifier
  {
    public Task<Result<SubscriptionWebhookNotification>> VerifyAndParseAsync(
      SubscriptionProvider provider,
      string rawPayload,
      IReadOnlyDictionary<string, string> headers,
      CancellationToken cancellationToken = default)
    {
      if (!headers.TryGetValue("Stripe-Signature", out var sig) || sig != "valid")
      {
        return Task.FromResult(Result.Failure<SubscriptionWebhookNotification>(SubscriptionErrors.InvalidWebhookSignature));
      }

      return Task.FromResult(Result.Success(new SubscriptionWebhookNotification(
        SubscriptionProvider.Stripe,
        "evt_obs_1",
        "invoice.paid",
        SubscriptionWebhookEventKind.ActivatedOrRenewed,
        ExternalSubscriptionId.Create("sub_obs_1").Value,
        userId,
        PlanCode.Create("liturg_mensal").Value,
        BaseNow.AddDays(60),
        ExternalCustomerId.Create("cus_obs_1").Value)));
    }
  }

  private sealed class StubReconciliationGateway(Guid userId) : ISubscriptionReconciliationGateway
  {
    public Task<Result<ReconciledSubscriptionSnapshot>> FetchSubscriptionAsync(
      SubscriptionProvider provider,
      ExternalSubscriptionId externalSubscriptionId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(new ReconciledSubscriptionSnapshot(
        SubscriptionProvider.Stripe,
        externalSubscriptionId,
        ExternalCustomerId.Create("cus_obs_1").Value,
        PlanCode.Create("liturg_anual").Value,
        SubscriptionStatus.Active,
        BaseNow.AddDays(365),
        userId)));
  }

  private sealed class StubWebhookEnricher : ISubscriptionWebhookEnricher
  {
    public Task<Result<ResolvedWebhookChargeContext>> ResolveChargeContextAsync(
      SubscriptionProvider provider,
      string? externalInvoiceId,
      string? externalChargeId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(new ResolvedWebhookChargeContext(null, null)));
  }

  private sealed class InMemoryBillingCustomerRepository : IBillingCustomerRepository
  {
    private readonly List<BillingCustomer> _items = [];

    public Task<BillingCustomer?> GetByUserAsync(Guid userId, SubscriptionProvider provider, CancellationToken cancellationToken = default) =>
      Task.FromResult(_items.FirstOrDefault(c => c.UserId == userId && c.Provider == provider));

    public Task<BillingCustomer?> GetByExternalCustomerIdAsync(
      SubscriptionProvider provider,
      ExternalCustomerId externalCustomerId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(_items.FirstOrDefault(c => c.Provider == provider && c.ExternalCustomerId == externalCustomerId));

    public Task<Result> UpsertAsync(BillingCustomer customer, CancellationToken cancellationToken = default)
    {
      var idx = _items.FindIndex(c => c.Id == customer.Id);
      if (idx >= 0) _items[idx] = customer;
      else _items.Add(customer);
      return Task.FromResult(Result.Success());
    }
  }

  private sealed class InMemorySubscriptionRepository : ISubscriptionRepository
  {
    private readonly List<Subscription> _items = [];
    private readonly HashSet<string> _events = [];

    public Task<Subscription?> GetLatestByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
      Task.FromResult(_items.Where(s => s.UserId == userId).OrderByDescending(s => s.UpdatedAtUtc).FirstOrDefault());

    public Task<Subscription?> GetByExternalIdAsync(
      SubscriptionProvider provider,
      ExternalSubscriptionId externalSubscriptionId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(_items.FirstOrDefault(s => s.Provider == provider && s.ExternalSubscriptionId == externalSubscriptionId));

    public Task<Result> UpsertAsync(Subscription subscription, CancellationToken cancellationToken = default)
    {
      var idx = _items.FindIndex(s => s.Id == subscription.Id);
      if (idx >= 0) _items[idx] = subscription;
      else _items.Add(subscription);
      return Task.FromResult(Result.Success());
    }

    public Task<bool> HasProcessedWebhookEventAsync(SubscriptionProvider provider, string externalEventId, CancellationToken cancellationToken = default) =>
      Task.FromResult(_events.Contains($"{provider}:{externalEventId}"));

    public async Task<Result<WebhookApplyStatus>> ApplyWebhookUpdateAsync(
      SubscriptionProvider provider,
      string externalEventId,
      string eventType,
      DateTimeOffset processedAtUtc,
      Func<CancellationToken, Task<Result<Subscription?>>> applyMutation,
      CancellationToken cancellationToken = default,
      Guid? userId = null)
    {
      if (!_events.Add($"{provider}:{externalEventId}"))
      {
        return Result.Success(WebhookApplyStatus.Duplicate);
      }

      var mutation = await applyMutation(cancellationToken);
      if (mutation.IsFailure)
      {
        return Result.Failure<WebhookApplyStatus>(mutation.Error);
      }

      if (mutation.Value is not null)
      {
        await UpsertAsync(mutation.Value, cancellationToken);
      }

      return Result.Success(WebhookApplyStatus.Processed);
    }

    public Task<IReadOnlyDictionary<Guid, Subscription>> GetLatestByUserIdsAsync(
      IReadOnlyCollection<Guid> userIds,
      CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyDictionary<Guid, Subscription>>(new Dictionary<Guid, Subscription>());

    public Task<IReadOnlyList<Guid>> FindUserIdsByLatestFilterAsync(
      SubscriptionStatus? status,
      SubscriptionProvider? provider,
      CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyList<Guid>>([]);

    public Task<IReadOnlyList<Guid>> ListAllUserIdsWithSubscriptionAsync(CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyList<Guid>>([]);

    public Task<IReadOnlyList<ProcessedWebhookRecord>> ListRecentWebhooksByUserIdAsync(
      Guid userId,
      int limit,
      CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyList<ProcessedWebhookRecord>>([]);
  }
}
