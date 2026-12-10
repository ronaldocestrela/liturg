using Liturg.Modules.Subscriptions.Application;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;
using Microsoft.Extensions.Logging.Abstractions;

namespace Liturg.Tests.Unit.Subscriptions;

/// <summary>
/// Testa os casos de uso da camada Application do módulo Subscriptions.
/// </summary>
public sealed class SubscriptionsApplicationTests
{
  private static readonly DateTimeOffset BaseNow = new(2026, 12, 8, 14, 0, 0, TimeSpan.Zero);

  [Fact]
  public async Task SubscriptionAccessService_grants_access_for_active_grace_and_valid_canceled()
  {
    var repo = new InMemorySubscriptionRepository();
    var clock = new FixedTimeProvider(BaseNow);
    var service = new SubscriptionAccessService(repo, clock);
    var userId = Guid.NewGuid();

    // Sem assinatura -> acesso negado.
    var none = await service.HasActiveSubscriptionAsync(userId);
    Assert.True(none.IsSuccess);
    Assert.False(none.Value.HasActiveAccess);
    Assert.Null(none.Value.PlanCode);

    // Assinatura ativa -> acesso liberado.
    var sub = Subscription.Create(
      userId,
      PlanCode.Create("liturg_mensal").Value,
      SubscriptionStatus.Active,
      SubscriptionProvider.Stripe,
      ExternalSubscriptionId.Create("sub_001").Value,
      SubscriptionPeriod.Create(BaseNow.AddDays(30)).Value,
      BaseNow).Value;
    await repo.UpsertAsync(sub);

    var active = await service.HasActiveSubscriptionAsync(userId);
    Assert.True(active.IsSuccess);
    Assert.True(active.Value.HasActiveAccess);
    Assert.Equal("liturg_mensal", active.Value.PlanCode);

    // Cancelada ainda dentro do ciclo pago -> acesso liberado.
    sub.Cancel(SubscriptionPeriod.Create(BaseNow.AddDays(30)).Value, BaseNow.AddDays(1));
    await repo.UpsertAsync(sub);

    var canceledInPeriod = await service.HasActiveSubscriptionAsync(userId);
    Assert.True(canceledInPeriod.IsSuccess);
    Assert.True(canceledInPeriod.Value.HasActiveAccess);

    // Após o término do ciclo -> acesso negado automaticamente.
    clock.Advance(TimeSpan.FromDays(31));
    var afterPeriod = await service.HasActiveSubscriptionAsync(userId);
    Assert.True(afterPeriod.IsSuccess);
    Assert.False(afterPeriod.Value.HasActiveAccess);
    Assert.Null(afterPeriod.Value.PlanCode);
  }

  [Fact]
  public async Task VerifyAndSyncStoreReceipt_creates_updates_and_prevents_hijack()
  {
    var repo = new InMemorySubscriptionRepository();
    var customerRepo = new InMemoryBillingCustomerRepository();
    var clock = new FixedTimeProvider(BaseNow);
    var verifier = new StubReceiptVerifier(Result.Success(new VerifiedSubscriptionReceipt(
      SubscriptionProvider.GooglePlay,
      ExternalSubscriptionId.Create("gp_order_1").Value,
      PlanCode.Create("liturg_mensal").Value,
      SubscriptionStatus.Active,
      BaseNow.AddDays(30))));

    var command = new VerifyAndSyncStoreReceiptCommand(repo, customerRepo, verifier, clock);
    var ownerId = Guid.NewGuid();
    var otherUserId = Guid.NewGuid();

    var first = await command.ExecuteAsync(ownerId, SubscriptionProvider.GooglePlay, "purchase_token_xyz");
    Assert.True(first.IsSuccess);
    Assert.True(first.Value.HasActiveAccess);
    Assert.Equal("liturg_mensal", first.Value.PlanCode);

    // Outro usuário tentando reutilizar o mesmo recibo -> Conflict (422).
    var hijack = await command.ExecuteAsync(otherUserId, SubscriptionProvider.GooglePlay, "purchase_token_xyz");
    Assert.True(hijack.IsFailure);
    Assert.Equal(ErrorType.Conflict, hijack.Error.ErrorType);
    Assert.Equal(SubscriptionErrors.ReceiptAlreadyLinkedToAnotherUser.Code, hijack.Error.Code);

    // Mesmo usuário atualizando plano -> sucesso.
    verifier.NextResult = Result.Success(new VerifiedSubscriptionReceipt(
      SubscriptionProvider.GooglePlay,
      ExternalSubscriptionId.Create("gp_order_1").Value,
      PlanCode.Create("liturg_anual").Value,
      SubscriptionStatus.Active,
      BaseNow.AddDays(365)));

    var upgraded = await command.ExecuteAsync(ownerId, SubscriptionProvider.GooglePlay, "purchase_token_xyz");
    Assert.True(upgraded.IsSuccess);
    Assert.Equal("liturg_anual", upgraded.Value.PlanCode);
  }

  [Fact]
  public async Task VerifyAndSyncStoreReceipt_enforces_ownership_and_persists_billing_customer()
  {
    var repo = new InMemorySubscriptionRepository();
    var customerRepo = new InMemoryBillingCustomerRepository();
    var clock = new FixedTimeProvider(BaseNow);
    var ownerId = Guid.NewGuid();
    var intruderId = Guid.NewGuid();

    var verifier = new StubReceiptVerifier(Result.Success(new VerifiedSubscriptionReceipt(
      SubscriptionProvider.Stripe,
      ExternalSubscriptionId.Create("sub_stripe_owned").Value,
      PlanCode.Create("liturg_mensal").Value,
      SubscriptionStatus.Active,
      BaseNow.AddDays(30),
      ExternalCustomerId.Create("cus_owned_01").Value,
      ExpectedUserId: ownerId)));

    var command = new VerifyAndSyncStoreReceiptCommand(repo, customerRepo, verifier, clock);

    // Intruso tentando validar cs_... pertencente a ownerId -> 403 Forbidden.
    var forbidden = await command.ExecuteAsync(intruderId, SubscriptionProvider.Stripe, "cs_test_owned");
    Assert.True(forbidden.IsFailure);
    Assert.Equal(ErrorType.Forbidden, forbidden.Error.ErrorType);
    Assert.Equal(SubscriptionErrors.ReceiptOwnershipMismatch.Code, forbidden.Error.Code);

    // Titular legítimo valida e persiste BillingCustomer automaticamente.
    var ok = await command.ExecuteAsync(ownerId, SubscriptionProvider.Stripe, "cs_test_owned");
    Assert.True(ok.IsSuccess);
    var persistedCustomer = await customerRepo.GetByUserAsync(ownerId, SubscriptionProvider.Stripe);
    Assert.NotNull(persistedCustomer);
    Assert.Equal("cus_owned_01", persistedCustomer!.ExternalCustomerId.Value);

    // Outro usuário enviando sessão sem ExpectedUserId mas com o mesmo cus_owned_01 -> 403 Forbidden.
    verifier.NextResult = Result.Success(new VerifiedSubscriptionReceipt(
      SubscriptionProvider.Stripe,
      ExternalSubscriptionId.Create("sub_stripe_owned_2").Value,
      PlanCode.Create("liturg_mensal").Value,
      SubscriptionStatus.Active,
      BaseNow.AddDays(30),
      ExternalCustomerId.Create("cus_owned_01").Value,
      ExpectedUserId: null));

    var customerHijack = await command.ExecuteAsync(intruderId, SubscriptionProvider.Stripe, "cs_test_owned_2");
    Assert.True(customerHijack.IsFailure);
    Assert.Equal(ErrorType.Forbidden, customerHijack.Error.ErrorType);
    Assert.Equal(SubscriptionErrors.ReceiptOwnershipMismatch.Code, customerHijack.Error.Code);
  }

  [Fact]
  public async Task ProcessSubscriptionWebhook_updates_state_and_is_idempotent()
  {
    var repo = new InMemorySubscriptionRepository();
    var clock = new FixedTimeProvider(BaseNow);
    var userId = Guid.NewGuid();
    var externalId = ExternalSubscriptionId.Create("sub_stripe_99").Value;

    var sub = Subscription.Create(
      userId,
      PlanCode.Create("liturg_mensal").Value,
      SubscriptionStatus.Active,
      SubscriptionProvider.Stripe,
      externalId,
      SubscriptionPeriod.Create(BaseNow.AddDays(30)).Value,
      BaseNow).Value;
    await repo.UpsertAsync(sub);

    var webhookVerifier = new StubWebhookVerifier(Result.Success(new SubscriptionWebhookNotification(
      SubscriptionProvider.Stripe,
      "evt_revoke_01",
      "charge.refunded",
      SubscriptionWebhookEventKind.Revoked,
      externalId,
      userId,
      null,
      null)));

    var command = new ProcessSubscriptionWebhookCommand(
      repo,
      new InMemoryBillingCustomerRepository(),
      webhookVerifier,
      new UnusedReconciliationGateway(),
      new UnusedWebhookEnricher(),
      new UnusedPlanCatalog(),
      clock,
      NullLogger<ProcessSubscriptionWebhookCommand>.Instance);
    var headers = new Dictionary<string, string>();

    var first = await command.ExecuteAsync(SubscriptionProvider.Stripe, "{}", headers);
    Assert.True(first.IsSuccess);
    Assert.Equal(WebhookApplyStatus.Processed, first.Value.Status);

    var query = new GetCurrentSubscriptionQuery(repo, clock);
    var current = await query.ExecuteAsync(userId);
    Assert.True(current.IsSuccess);
    Assert.False(current.Value.HasActiveAccess);
    Assert.Equal(SubscriptionStatus.Revoked, current.Value.Status);

    // Reenvio do mesmo evento -> ignorado com idempotência.
    var duplicate = await command.ExecuteAsync(SubscriptionProvider.Stripe, "{}", headers);
    Assert.True(duplicate.IsSuccess);
    Assert.Equal(WebhookApplyStatus.Duplicate, duplicate.Value.Status);
  }

  [Fact]
  public async Task ProcessSubscriptionWebhook_returns_unauthorized_when_signature_fails()
  {
    var repo = new InMemorySubscriptionRepository();
    var clock = new FixedTimeProvider(BaseNow);
    var webhookVerifier = new StubWebhookVerifier(
      Result.Failure<SubscriptionWebhookNotification>(SubscriptionErrors.InvalidWebhookSignature));

    var command = new ProcessSubscriptionWebhookCommand(
      repo,
      new InMemoryBillingCustomerRepository(),
      webhookVerifier,
      new UnusedReconciliationGateway(),
      new UnusedWebhookEnricher(),
      new UnusedPlanCatalog(),
      clock,
      NullLogger<ProcessSubscriptionWebhookCommand>.Instance);
    var result = await command.ExecuteAsync(SubscriptionProvider.Stripe, "{}", new Dictionary<string, string>());

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.Unauthorized, result.Error.ErrorType);
  }

  private sealed class FixedTimeProvider(DateTimeOffset initialUtc) : TimeProvider
  {
    private DateTimeOffset _current = initialUtc;
    public override DateTimeOffset GetUtcNow() => _current;
    public void Advance(TimeSpan delta) => _current = _current.Add(delta);
  }

  private sealed class StubReceiptVerifier(Result<VerifiedSubscriptionReceipt> initial) : ISubscriptionReceiptVerifier
  {
    public Result<VerifiedSubscriptionReceipt> NextResult { get; set; } = initial;

    public Task<Result<VerifiedSubscriptionReceipt>> VerifyAsync(
      SubscriptionProvider provider,
      ReceiptToken receiptToken,
      string? productId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(NextResult);
  }

  private sealed class StubWebhookVerifier(Result<SubscriptionWebhookNotification> initial) : ISubscriptionWebhookVerifier
  {
    public Result<SubscriptionWebhookNotification> NextResult { get; set; } = initial;

    public Task<Result<SubscriptionWebhookNotification>> VerifyAndParseAsync(
      SubscriptionProvider provider,
      string rawPayload,
      IReadOnlyDictionary<string, string> headers,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(NextResult);
  }

  private sealed class InMemorySubscriptionRepository : ISubscriptionRepository
  {
    private readonly List<Subscription> _items = [];
    private readonly HashSet<(SubscriptionProvider Provider, string EventId)> _events = [];

    public Task<Subscription?> GetLatestByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
      var latest = _items
        .Where(s => s.UserId == userId)
        .OrderByDescending(s => s.UpdatedAtUtc)
        .FirstOrDefault();
      return Task.FromResult(latest);
    }

    public Task<Subscription?> GetByExternalIdAsync(
      SubscriptionProvider provider,
      ExternalSubscriptionId externalSubscriptionId,
      CancellationToken cancellationToken = default)
    {
      var found = _items.FirstOrDefault(s =>
        s.Provider == provider && s.ExternalSubscriptionId == externalSubscriptionId);
      return Task.FromResult(found);
    }

    public Task<Result> UpsertAsync(Subscription subscription, CancellationToken cancellationToken = default)
    {
      var idx = _items.FindIndex(s => s.Id == subscription.Id);
      if (idx >= 0)
      {
        _items[idx] = subscription;
      }
      else
      {
        _items.Add(subscription);
      }

      return Task.FromResult(Result.Success());
    }

    public Task<bool> HasProcessedWebhookEventAsync(
      SubscriptionProvider provider,
      string externalEventId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(_events.Contains((provider, externalEventId)));

    public async Task<Result<WebhookApplyStatus>> ApplyWebhookUpdateAsync(
      SubscriptionProvider provider,
      string externalEventId,
      string eventType,
      DateTimeOffset processedAtUtc,
      Func<CancellationToken, Task<Result<Subscription?>>> applyMutation,
      CancellationToken cancellationToken = default,
      Guid? userId = null)
    {
      var key = (provider, externalEventId);
      if (!_events.Add(key))
      {
        return Result.Success(WebhookApplyStatus.Duplicate);
      }

      var mutation = await applyMutation(cancellationToken);
      if (mutation.IsFailure)
      {
        _events.Remove(key);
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
      CancellationToken cancellationToken = default)
    {
      var list = _items
        .GroupBy(s => s.UserId)
        .Select(g => g.OrderByDescending(s => s.UpdatedAtUtc).First())
        .Where(s => (!status.HasValue || s.Status == status.Value) && (!provider.HasValue || s.Provider == provider.Value))
        .Select(s => s.UserId)
        .ToList();
      return Task.FromResult<IReadOnlyList<Guid>>(list);
    }

    public Task<IReadOnlyList<Guid>> ListAllUserIdsWithSubscriptionAsync(CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyList<Guid>>(_items.Select(s => s.UserId).Distinct().ToList());

    public Task<IReadOnlyList<ProcessedWebhookRecord>> ListRecentWebhooksByUserIdAsync(
      Guid userId,
      int limit,
      CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyList<ProcessedWebhookRecord>>([]);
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
      if (idx >= 0)
      {
        _items[idx] = customer;
      }
      else
      {
        _items.Add(customer);
      }

      return Task.FromResult(Result.Success());
    }
  }

  private sealed class UnusedReconciliationGateway : ISubscriptionReconciliationGateway
  {
    public Task<Result<ReconciledSubscriptionSnapshot>> FetchSubscriptionAsync(
      SubscriptionProvider provider,
      ExternalSubscriptionId externalSubscriptionId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Failure<ReconciledSubscriptionSnapshot>(SubscriptionErrors.ProviderUnavailable));
  }

  private sealed class UnusedWebhookEnricher : ISubscriptionWebhookEnricher
  {
    public Task<Result<ResolvedWebhookChargeContext>> ResolveChargeContextAsync(
      SubscriptionProvider provider,
      string? externalInvoiceId,
      string? externalChargeId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(new ResolvedWebhookChargeContext(null, null)));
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
