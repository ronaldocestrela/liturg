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
