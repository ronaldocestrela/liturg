using Liturg.Modules.Subscriptions.Application;
using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;
using Microsoft.Extensions.Logging.Abstractions;

namespace Liturg.Tests.Unit.Subscriptions;

/// <summary>
/// Testes unitários do contrato administrativo <see cref="SubscriptionAdminService"/> e proteção do provedor Manual (ADR-0044).
/// </summary>
public sealed class SubscriptionAdminServiceTests
{
  private static readonly DateTimeOffset BaseNow = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

  [Fact]
  public async Task ApplyManualOverride_grants_courtesy_and_revokes_existing_subscription()
  {
    var repo = new FakeSubscriptionRepository();
    var clock = new FixedClock(BaseNow);
    var service = new SubscriptionAdminService(repo, clock);
    var userId = Guid.NewGuid();

    // Concessão manual exige data futura.
    var pastResult = await service.ApplyManualOverrideAsync(
      userId,
      new ManualSubscriptionOverrideRequest("Active", "courtesy_30d", BaseNow.AddMinutes(-5)));
    Assert.True(pastResult.IsFailure);
    Assert.Equal(ErrorType.Validation, pastResult.Error.ErrorType);

    // Concessão válida cria assinatura com provedor Manual e acesso ativo.
    var granted = await service.ApplyManualOverrideAsync(
      userId,
      new ManualSubscriptionOverrideRequest("Active", "courtesy_30d", BaseNow.AddDays(30)));
    Assert.True(granted.IsSuccess);
    Assert.True(granted.Value.HasActiveAccess);
    Assert.Equal("Manual", granted.Value.Provider);
    Assert.Equal("courtesy_30d", granted.Value.PlanCode);

    // Revogação imediata desativa o entitlement.
    var revoked = await service.ApplyManualOverrideAsync(
      userId,
      new ManualSubscriptionOverrideRequest("Revoked", null, null));
    Assert.True(revoked.IsSuccess);
    Assert.False(revoked.Value.HasActiveAccess);
    Assert.Equal("Revoked", revoked.Value.Status);
  }

  [Fact]
  public async Task Public_receipt_and_webhook_commands_reject_Manual_provider()
  {
    var repo = new FakeSubscriptionRepository();
    var clock = new FixedClock(BaseNow);

    var receiptCmd = new VerifyAndSyncStoreReceiptCommand(
      repo,
      new UnusedBillingCustomerRepository(),
      new UnusedReceiptVerifier(),
      clock);
    var receiptResult = await receiptCmd.ExecuteAsync(Guid.NewGuid(), SubscriptionProvider.Manual, "tok_123");
    Assert.True(receiptResult.IsFailure);
    Assert.Equal(SubscriptionErrors.InvalidProvider.Code, receiptResult.Error.Code);

    var webhookCmd = new ProcessSubscriptionWebhookCommand(
      repo,
      new UnusedBillingCustomerRepository(),
      new UnusedWebhookVerifier(),
      new UnusedReconciliationGateway(),
      new UnusedWebhookEnricher(),
      new UnusedPlanCatalog(),
      clock,
      NullLogger<ProcessSubscriptionWebhookCommand>.Instance);
    var webhookResult = await webhookCmd.ExecuteAsync(SubscriptionProvider.Manual, "{}", new Dictionary<string, string>());
    Assert.True(webhookResult.IsFailure);
    Assert.Equal(SubscriptionErrors.InvalidProvider.Code, webhookResult.Error.Code);
  }

  [Fact]
  public async Task GetUserSubscriptionDetail_exposes_external_customer_id_and_reconcile_updates_stripe_subscription()
  {
    var repo = new FakeSubscriptionRepository();
    var customers = new InMemoryBillingCustomerRepository();
    var clock = new FixedClock(BaseNow);
    var userId = Guid.NewGuid();

    var initialSub = Subscription.Create(
      userId,
      PlanCode.Create("liturg_mensal").Value,
      SubscriptionStatus.GracePeriod,
      SubscriptionProvider.Stripe,
      ExternalSubscriptionId.Create("sub_reconcile_1").Value,
      SubscriptionPeriod.Create(BaseNow.AddDays(5)).Value,
      BaseNow.AddDays(-1)).Value;
    await repo.UpsertAsync(initialSub);

    var initialCustomer = BillingCustomer.Create(
      userId,
      SubscriptionProvider.Stripe,
      ExternalCustomerId.Create("cus_reconcile_1").Value,
      BaseNow.AddDays(-1)).Value;
    await customers.UpsertAsync(initialCustomer);

    var gateway = new StubReconciliationGateway(Result.Success(new ReconciledSubscriptionSnapshot(
      SubscriptionProvider.Stripe,
      ExternalSubscriptionId.Create("sub_reconcile_1").Value,
      ExternalCustomerId.Create("cus_reconcile_1").Value,
      PlanCode.Create("liturg_anual").Value,
      SubscriptionStatus.Active,
      BaseNow.AddDays(365),
      userId)));

    var service = new SubscriptionAdminService(repo, clock, customers, gateway);

    var detail = await service.GetUserSubscriptionDetailAsync(userId);
    Assert.True(detail.IsSuccess);
    Assert.Equal("cus_reconcile_1", detail.Value.ExternalCustomerId);
    Assert.Equal("sub_reconcile_1", detail.Value.CurrentSubscription!.ExternalSubscriptionId);

    var reconciled = await service.ReconcileSubscriptionAsync(userId);
    Assert.True(reconciled.IsSuccess);
    Assert.Equal("Active", reconciled.Value.Status);
    Assert.Equal("liturg_anual", reconciled.Value.PlanCode);
    Assert.Equal(BaseNow.AddDays(365), reconciled.Value.CurrentPeriodEndUtc);
  }

  [Fact]
  public async Task ReconcileSubscription_returns_not_found_for_missing_and_conflict_for_manual_provider()
  {
    var repo = new FakeSubscriptionRepository();
    var clock = new FixedClock(BaseNow);
    var service = new SubscriptionAdminService(
      repo,
      clock,
      new InMemoryBillingCustomerRepository(),
      new StubReconciliationGateway(Result.Failure<ReconciledSubscriptionSnapshot>(SubscriptionErrors.WebhookEnrichmentFailed)));

    var missing = await service.ReconcileSubscriptionAsync(Guid.NewGuid());
    Assert.True(missing.IsFailure);
    Assert.Equal(SubscriptionErrors.NotFound.Code, missing.Error.Code);

    var manualUserId = Guid.NewGuid();
    await service.ApplyManualOverrideAsync(
      manualUserId,
      new ManualSubscriptionOverrideRequest("Active", "manual_courtesy", BaseNow.AddDays(15)));

    var manualReconcile = await service.ReconcileSubscriptionAsync(manualUserId);
    Assert.True(manualReconcile.IsFailure);
    Assert.Equal(SubscriptionErrors.ReconciliationNotSupportedForProvider.Code, manualReconcile.Error.Code);
  }

  private sealed class InMemoryBillingCustomerRepository : IBillingCustomerRepository
  {
    private readonly List<BillingCustomer> _items = [];

    public Task<BillingCustomer?> GetByUserAsync(
      Guid userId,
      SubscriptionProvider provider,
      CancellationToken cancellationToken = default) =>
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

  private sealed class StubReconciliationGateway(Result<ReconciledSubscriptionSnapshot> response) : ISubscriptionReconciliationGateway
  {
    public Task<Result<ReconciledSubscriptionSnapshot>> FetchSubscriptionAsync(
      SubscriptionProvider provider,
      ExternalSubscriptionId externalSubscriptionId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(response);
  }

  private sealed class FixedClock(DateTimeOffset now) : TimeProvider
  {
    public override DateTimeOffset GetUtcNow() => now;
  }

  private sealed class UnusedBillingCustomerRepository : IBillingCustomerRepository
  {
    public Task<BillingCustomer?> GetByUserAsync(
      Guid userId,
      SubscriptionProvider provider,
      CancellationToken cancellationToken = default) =>
      Task.FromResult<BillingCustomer?>(null);

    public Task<BillingCustomer?> GetByExternalCustomerIdAsync(
      SubscriptionProvider provider,
      ExternalCustomerId externalCustomerId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult<BillingCustomer?>(null);

    public Task<Result> UpsertAsync(BillingCustomer customer, CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success());
  }

  private sealed class UnusedReceiptVerifier : ISubscriptionReceiptVerifier
  {
    public Task<Result<VerifiedSubscriptionReceipt>> VerifyAsync(
      SubscriptionProvider provider,
      ReceiptToken receiptToken,
      string? productId,
      CancellationToken cancellationToken = default) =>
      throw new InvalidOperationException("Não deve ser chamado para provedor Manual.");
  }

  private sealed class UnusedWebhookVerifier : ISubscriptionWebhookVerifier
  {
    public Task<Result<SubscriptionWebhookNotification>> VerifyAndParseAsync(
      SubscriptionProvider provider,
      string rawPayload,
      IReadOnlyDictionary<string, string> headers,
      CancellationToken cancellationToken = default) =>
      throw new InvalidOperationException("Não deve ser chamado para provedor Manual.");
  }

  private sealed class FakeSubscriptionRepository : ISubscriptionRepository
  {
    private readonly List<Subscription> _items = [];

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

    public Task<bool> HasProcessedWebhookEventAsync(
      SubscriptionProvider provider,
      string externalEventId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(false);

    public Task<Result<WebhookApplyStatus>> ApplyWebhookUpdateAsync(
      SubscriptionProvider provider,
      string externalEventId,
      string eventType,
      DateTimeOffset processedAtUtc,
      Func<CancellationToken, Task<Result<Subscription?>>> applyMutation,
      CancellationToken cancellationToken = default,
      Guid? userId = null) =>
      Task.FromResult(Result.Success(WebhookApplyStatus.Processed));

    public Task<IReadOnlyDictionary<Guid, Subscription>> GetLatestByUserIdsAsync(
      IReadOnlyCollection<Guid> userIds,
      CancellationToken cancellationToken = default)
    {
      var set = userIds.ToHashSet();
      IReadOnlyDictionary<Guid, Subscription> map = _items
        .Where(s => set.Contains(s.UserId))
        .GroupBy(s => s.UserId)
        .ToDictionary(g => g.Key, g => g.OrderByDescending(s => s.UpdatedAtUtc).First());
      return Task.FromResult(map);
    }

    public Task<IReadOnlyList<Guid>> FindUserIdsByLatestFilterAsync(
      SubscriptionStatus? status,
      SubscriptionProvider? provider,
      CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyList<Guid>>([]);

    public Task<IReadOnlyList<Guid>> ListAllUserIdsWithSubscriptionAsync(CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyList<Guid>>(_items.Select(s => s.UserId).Distinct().ToList());

    public Task<IReadOnlyList<ProcessedWebhookRecord>> ListRecentWebhooksByUserIdAsync(
      Guid userId,
      int limit,
      CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyList<ProcessedWebhookRecord>>([]);
  }

  private sealed class UnusedReconciliationGateway : ISubscriptionReconciliationGateway
  {
    public Task<Result<ReconciledSubscriptionSnapshot>> FetchSubscriptionAsync(
      SubscriptionProvider provider,
      ExternalSubscriptionId externalSubscriptionId,
      CancellationToken cancellationToken = default) =>
      throw new InvalidOperationException("Não deve ser chamado para provedor Manual.");
  }

  private sealed class UnusedWebhookEnricher : ISubscriptionWebhookEnricher
  {
    public Task<Result<ResolvedWebhookChargeContext>> ResolveChargeContextAsync(
      SubscriptionProvider provider,
      string? externalInvoiceId,
      string? externalChargeId,
      CancellationToken cancellationToken = default) =>
      throw new InvalidOperationException("Não deve ser chamado para provedor Manual.");
  }

  private sealed class UnusedPlanCatalog : IPaymentPlanCatalog
  {
    public bool IsProviderEnabled(SubscriptionProvider provider) => false;
    public IReadOnlyList<SubscriptionPlanOption> ListEnabledPlans(SubscriptionProvider provider) => [];
    public Result<ResolvedPaymentPlan> ResolvePlan(SubscriptionProvider provider, PlanCode planCode) =>
      Result.Failure<ResolvedPaymentPlan>(SubscriptionErrors.ProviderUnavailable);
    public PlanCode? ResolvePlanCodeByPriceId(SubscriptionProvider provider, string providerPriceId) => null;
  }
}
