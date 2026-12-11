using Liturg.Modules.Subscriptions.Application;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Subscriptions;

/// <summary>
/// Testa as regras de negócio de <see cref="CreateSubscriptionCheckoutCommand"/> e <see cref="ListSubscriptionPlansQuery"/> (Fase 2).
/// </summary>
public sealed class CreateSubscriptionCheckoutCommandTests
{
  private static readonly DateTimeOffset BaseNow = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

  [Theory]
  [InlineData("https://evil.example/assistente")]
  [InlineData("http://evil.example/conta")]
  [InlineData("//evil.example/assistente")]
  [InlineData("/assistente?redirect=https://evil.example")]
  [InlineData("/admin")]
  [InlineData("../conta")]
  public async Task ExecuteAsync_rejects_open_redirect_or_unlisted_return_paths(string maliciousPath)
  {
    var command = BuildCommand(out _, out _, out var gateway);

    var result = await command.ExecuteAsync(
      Guid.NewGuid(),
      "fiel@liturg.test",
      "liturg_mensal",
      maliciousPath);

    Assert.True(result.IsFailure);
    Assert.Equal(SubscriptionErrors.InvalidReturnPath.Code, result.Error.Code);
    Assert.Equal(ErrorType.Validation, result.Error.ErrorType);
    Assert.Null(gateway.LastRequest);
  }

  [Theory]
  [InlineData(SubscriptionStatus.Active)]
  [InlineData(SubscriptionStatus.GracePeriod)]
  public async Task ExecuteAsync_blocks_duplicate_checkout_for_active_or_grace_period_subscriber(
    SubscriptionStatus existingStatus)
  {
    var command = BuildCommand(out var subRepo, out _, out var gateway);
    var userId = Guid.NewGuid();
    var existing = Subscription.Create(
      userId,
      PlanCode.Create("liturg_mensal").Value,
      existingStatus,
      SubscriptionProvider.Stripe,
      ExternalSubscriptionId.Create("sub_existing_1").Value,
      SubscriptionPeriod.Create(BaseNow.AddDays(15)).Value,
      BaseNow.AddDays(-15)).Value;
    await subRepo.UpsertAsync(existing);

    var result = await command.ExecuteAsync(userId, "fiel@liturg.test", "liturg_anual", "/conta");

    Assert.True(result.IsFailure);
    Assert.Equal(SubscriptionErrors.ActiveSubscriptionAlreadyExists.Code, result.Error.Code);
    Assert.Equal(ErrorType.Conflict, result.Error.ErrorType);
    Assert.Null(gateway.LastRequest);
  }

  [Fact]
  public async Task ExecuteAsync_creates_session_persists_billing_customer_and_applies_trial_for_new_subscriber()
  {
    var command = BuildCommand(out _, out var customerRepo, out var gateway, trialDays: 7);
    var userId = Guid.NewGuid();

    var result = await command.ExecuteAsync(userId, "fiel@liturg.test", "liturg_mensal", null);

    Assert.True(result.IsSuccess);
    Assert.Equal("https://checkout.stripe.com/c/pay/cs_test_001", result.Value.CheckoutUrl);
    Assert.Equal("cs_test_001", result.Value.SessionId);
    Assert.Equal("stripe", result.Value.Provider);

    Assert.NotNull(gateway.LastRequest);
    Assert.Equal(userId, gateway.LastRequest!.UserId);
    Assert.Equal("fiel@liturg.test", gateway.LastRequest.CustomerEmail);
    Assert.Null(gateway.LastRequest.ExistingExternalCustomerId);
    Assert.Equal("price_mensal_test", gateway.LastRequest.ProviderPriceId);
    Assert.Equal(7, gateway.LastRequest.TrialDays);
    Assert.Equal("/assistente", gateway.LastRequest.ReturnPath);
    Assert.StartsWith($"checkout:{userId:N}:liturg_mensal:/assistente:", gateway.LastRequest.IdempotencyKey);

    var persisted = await customerRepo.GetByUserAsync(userId, SubscriptionProvider.Stripe);
    Assert.NotNull(persisted);
    Assert.Equal("cus_created_001", persisted!.ExternalCustomerId.Value);
  }

  [Fact]
  public async Task ExecuteAsync_reuses_billing_customer_and_suppresses_trial_for_returning_expired_subscriber()
  {
    var command = BuildCommand(out var subRepo, out var customerRepo, out var gateway, trialDays: 7);
    var userId = Guid.NewGuid();

    var expired = Subscription.Create(
      userId,
      PlanCode.Create("liturg_mensal").Value,
      SubscriptionStatus.Expired,
      SubscriptionProvider.Stripe,
      ExternalSubscriptionId.Create("sub_old_1").Value,
      SubscriptionPeriod.Create(BaseNow.AddDays(-5)).Value,
      BaseNow.AddDays(-35)).Value;
    await subRepo.UpsertAsync(expired);

    var existingCustomer = BillingCustomer.Create(
      userId,
      SubscriptionProvider.Stripe,
      ExternalCustomerId.Create("cus_existing_99").Value,
      BaseNow.AddDays(-35)).Value;
    await customerRepo.UpsertAsync(existingCustomer);

    gateway.NextResult = Result.Success(new PaymentCheckoutSessionResult(
      SubscriptionProvider.Stripe,
      "cs_test_002",
      CheckoutSessionUrl.Create("https://checkout.stripe.com/c/pay/cs_test_002").Value,
      ExternalCustomerId.Create("cus_existing_99").Value));

    var result = await command.ExecuteAsync(userId, "fiel@liturg.test", "liturg_anual", "/conta/");

    Assert.True(result.IsSuccess);
    Assert.NotNull(gateway.LastRequest);
    Assert.Equal("cus_existing_99", gateway.LastRequest!.ExistingExternalCustomerId?.Value);
    Assert.Equal(0, gateway.LastRequest.TrialDays);
    Assert.Equal("/conta", gateway.LastRequest.ReturnPath);
  }

  [Fact]
  public async Task ExecuteAsync_uses_deterministic_idempotency_key_within_short_window()
  {
    var clock = new FixedClockProvider(BaseNow);
    var subRepo = new InMemorySubRepo();
    var customerRepo = new InMemoryCustomerRepo();
    var catalog = new StubPlanCatalog(true, 0);
    var gateway = new CapturingCheckoutGateway();
    var command = new CreateSubscriptionCheckoutCommand(subRepo, customerRepo, catalog, gateway, clock);
    var userId = Guid.NewGuid();

    await command.ExecuteAsync(userId, "fiel@liturg.test", "liturg_mensal", "/assistente");
    var firstKey = gateway.LastRequest!.IdempotencyKey;

    clock.Advance(TimeSpan.FromSeconds(30));
    await command.ExecuteAsync(userId, "fiel@liturg.test", "liturg_mensal", "/assistente");
    var secondKey = gateway.LastRequest!.IdempotencyKey;

    clock.Advance(TimeSpan.FromSeconds(120));
    await command.ExecuteAsync(userId, "fiel@liturg.test", "liturg_mensal", "/assistente");
    var thirdKey = gateway.LastRequest!.IdempotencyKey;

    Assert.Equal(firstKey, secondKey);
    Assert.NotEqual(firstKey, thirdKey);
  }

  [Fact]
  public void ListSubscriptionPlansQuery_returns_formatted_plans_without_exposing_provider_price_ids()
  {
    var query = new ListSubscriptionPlansQuery(new StubPlanCatalog(enabled: true, trialDays: 7));

    var result = query.Execute();

    Assert.True(result.IsSuccess);
    Assert.True(result.Value.IsWebCheckoutEnabled);
    Assert.Equal("stripe", result.Value.Provider);
    Assert.Equal(2, result.Value.Plans.Count);
    Assert.Equal("liturg_mensal", result.Value.Plans[0].PlanCode);
    Assert.Equal("month", result.Value.Plans[0].BillingInterval);
    Assert.Equal("R$ 14,90", result.Value.Plans[0].FormattedPrice);
    Assert.Equal(7, result.Value.Plans[0].TrialDays);
    Assert.Equal("liturg_anual", result.Value.Plans[1].PlanCode);
    Assert.Equal("year", result.Value.Plans[1].BillingInterval);
    Assert.Equal("R$ 149,00", result.Value.Plans[1].FormattedPrice);
    Assert.True(result.Value.Plans[1].IsHighlighted);
  }

  [Fact]
  public void ListSubscriptionPlansQuery_reports_disabled_when_provider_is_off()
  {
    var query = new ListSubscriptionPlansQuery(new StubPlanCatalog(enabled: false, trialDays: 0));

    var result = query.Execute();

    Assert.True(result.IsSuccess);
    Assert.False(result.Value.IsWebCheckoutEnabled);
    Assert.Empty(result.Value.Plans);
  }

  private static CreateSubscriptionCheckoutCommand BuildCommand(
    out InMemorySubRepo subRepo,
    out InMemoryCustomerRepo customerRepo,
    out CapturingCheckoutGateway gateway,
    int trialDays = 0)
  {
    subRepo = new InMemorySubRepo();
    customerRepo = new InMemoryCustomerRepo();
    gateway = new CapturingCheckoutGateway();
    return new CreateSubscriptionCheckoutCommand(
      subRepo,
      customerRepo,
      new StubPlanCatalog(enabled: true, trialDays: trialDays),
      gateway,
      new FixedClockProvider(BaseNow));
  }

  private sealed class FixedClockProvider(DateTimeOffset initial) : TimeProvider
  {
    private DateTimeOffset _now = initial;
    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan delta) => _now = _now.Add(delta);
  }

  private sealed class StubPlanCatalog(bool enabled, int trialDays) : IPaymentPlanCatalog
  {
    private readonly List<ResolvedPaymentPlan> _plans =
    [
      new(
        SubscriptionPlanOption.Create(
          PlanCode.Create("liturg_mensal").Value,
          "Plano Mensal",
          SubscriptionBillingInterval.Month,
          1490,
          "BRL",
          trialDays,
          false).Value,
        "price_mensal_test"),
      new(
        SubscriptionPlanOption.Create(
          PlanCode.Create("liturg_anual").Value,
          "Plano Anual",
          SubscriptionBillingInterval.Year,
          14900,
          "BRL",
          trialDays,
          true).Value,
        "price_anual_test")
    ];

    public bool IsProviderEnabled(SubscriptionProvider provider) =>
      enabled && provider == SubscriptionProvider.Stripe;

    public IReadOnlyList<SubscriptionPlanOption> ListEnabledPlans(SubscriptionProvider provider) =>
      IsProviderEnabled(provider) ? _plans.Select(p => p.Option).ToList() : [];

    public Result<ResolvedPaymentPlan> ResolvePlan(SubscriptionProvider provider, PlanCode planCode)
    {
      if (!IsProviderEnabled(provider))
      {
        return Result.Failure<ResolvedPaymentPlan>(SubscriptionErrors.ProviderUnavailable);
      }

      var match = _plans.FirstOrDefault(p =>
        string.Equals(p.Option.PlanCode.Value, planCode.Value, StringComparison.OrdinalIgnoreCase));

      return match is null
        ? Result.Failure<ResolvedPaymentPlan>(SubscriptionErrors.PlanNotFound)
        : Result.Success(match);
    }

    public PlanCode? ResolvePlanCodeByPriceId(SubscriptionProvider provider, string providerPriceId) =>
      _plans.FirstOrDefault(p => string.Equals(p.ProviderPriceId, providerPriceId, StringComparison.Ordinal))?.Option.PlanCode;
  }

  private sealed class CapturingCheckoutGateway : IPaymentCheckoutGateway
  {
    public CreateSubscriptionCheckoutRequest? LastRequest { get; private set; }

    public Result<PaymentCheckoutSessionResult> NextResult { get; set; } = Result.Success(
      new PaymentCheckoutSessionResult(
        SubscriptionProvider.Stripe,
        "cs_test_001",
        CheckoutSessionUrl.Create("https://checkout.stripe.com/c/pay/cs_test_001").Value,
        ExternalCustomerId.Create("cus_created_001").Value));

    public Task<Result<PaymentCheckoutSessionResult>> CreateSubscriptionCheckoutAsync(
      CreateSubscriptionCheckoutRequest request,
      CancellationToken cancellationToken = default)
    {
      LastRequest = request;
      return Task.FromResult(NextResult);
    }
  }

  private sealed class InMemoryCustomerRepo : IBillingCustomerRepository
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

  private sealed class InMemorySubRepo : ISubscriptionRepository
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
