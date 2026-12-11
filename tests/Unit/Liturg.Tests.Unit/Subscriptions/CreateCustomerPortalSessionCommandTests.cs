using Liturg.Modules.Subscriptions.Application;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Subscriptions;

/// <summary>
/// Testa as regras de negócio de <see cref="CreateCustomerPortalSessionCommand"/> (Fase 4).
/// </summary>
public sealed class CreateCustomerPortalSessionCommandTests
{
  private static readonly DateTimeOffset BaseNow = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

  [Fact]
  public async Task ExecuteAsync_rejects_empty_user_id()
  {
    var command = BuildCommand(out _, out _, out var gateway);

    var result = await command.ExecuteAsync(Guid.Empty, "/conta");

    Assert.True(result.IsFailure);
    Assert.Equal(SubscriptionErrors.InvalidUserId.Code, result.Error.Code);
    Assert.Equal(ErrorType.Validation, result.Error.ErrorType);
    Assert.Null(gateway.LastRequest);
  }

  [Theory]
  [InlineData("https://evil.example/conta")]
  [InlineData("http://evil.example/conta")]
  [InlineData("//evil.example/conta")]
  [InlineData("/conta?redirect=https://evil.example")]
  [InlineData("/admin")]
  [InlineData("../assistente")]
  public async Task ExecuteAsync_rejects_open_redirect_or_unlisted_return_paths(string maliciousPath)
  {
    var command = BuildCommand(out _, out _, out var gateway);

    var result = await command.ExecuteAsync(Guid.NewGuid(), maliciousPath);

    Assert.True(result.IsFailure);
    Assert.Equal(SubscriptionErrors.InvalidReturnPath.Code, result.Error.Code);
    Assert.Equal(ErrorType.Validation, result.Error.ErrorType);
    Assert.Null(gateway.LastRequest);
  }

  [Fact]
  public async Task ExecuteAsync_returns_not_found_when_user_has_no_billing_customer()
  {
    var command = BuildCommand(out _, out _, out var gateway);

    var result = await command.ExecuteAsync(Guid.NewGuid(), "/conta");

    Assert.True(result.IsFailure);
    Assert.Equal(SubscriptionErrors.BillingCustomerNotFound.Code, result.Error.Code);
    Assert.Equal(ErrorType.NotFound, result.Error.ErrorType);
    Assert.Null(gateway.LastRequest);
  }

  [Theory]
  [InlineData(SubscriptionProvider.Manual)]
  [InlineData(SubscriptionProvider.GooglePlay)]
  [InlineData(SubscriptionProvider.AppleAppStore)]
  public async Task ExecuteAsync_returns_conflict_when_subscription_belongs_to_non_stripe_provider(
    SubscriptionProvider provider)
  {
    var command = BuildCommand(out var subRepo, out _, out var gateway);
    var userId = Guid.NewGuid();
    var subscription = Subscription.Create(
      userId,
      PlanCode.Create("liturg_cortesia").Value,
      SubscriptionStatus.Active,
      provider,
      ExternalSubscriptionId.Create("ext_non_stripe_1").Value,
      SubscriptionPeriod.Create(BaseNow.AddDays(30)).Value,
      BaseNow.AddDays(-1)).Value;
    await subRepo.UpsertAsync(subscription);

    var result = await command.ExecuteAsync(userId, "/conta");

    Assert.True(result.IsFailure);
    Assert.Equal(SubscriptionErrors.PortalNotAvailableForProvider.Code, result.Error.Code);
    Assert.Equal(ErrorType.Conflict, result.Error.ErrorType);
    Assert.Null(gateway.LastRequest);
  }

  [Fact]
  public async Task ExecuteAsync_returns_conflict_when_active_manual_subscription_overrides_old_stripe_customer()
  {
    var command = BuildCommand(out var subRepo, out var customerRepo, out var gateway);
    var userId = Guid.NewGuid();

    await customerRepo.UpsertAsync(BillingCustomer.Create(
      userId,
      SubscriptionProvider.Stripe,
      ExternalCustomerId.Create("cus_old_stripe_1").Value,
      BaseNow.AddDays(-60)).Value);

    await subRepo.UpsertAsync(Subscription.Create(
      userId,
      PlanCode.Create("liturg_cortesia").Value,
      SubscriptionStatus.Active,
      SubscriptionProvider.Manual,
      ExternalSubscriptionId.Create("manual_grant_1").Value,
      SubscriptionPeriod.Create(BaseNow.AddDays(30)).Value,
      BaseNow.AddDays(-1)).Value);

    var result = await command.ExecuteAsync(userId, "/conta");

    Assert.True(result.IsFailure);
    Assert.Equal(SubscriptionErrors.PortalNotAvailableForProvider.Code, result.Error.Code);
    Assert.Null(gateway.LastRequest);
  }

  [Fact]
  public async Task ExecuteAsync_creates_portal_session_with_default_return_path_and_idempotency_key()
  {
    var command = BuildCommand(out _, out var customerRepo, out var gateway);
    var userId = Guid.NewGuid();
    await customerRepo.UpsertAsync(BillingCustomer.Create(
      userId,
      SubscriptionProvider.Stripe,
      ExternalCustomerId.Create("cus_portal_001").Value,
      BaseNow.AddDays(-10)).Value);

    var result = await command.ExecuteAsync(userId, null);

    Assert.True(result.IsSuccess);
    Assert.Equal("https://billing.stripe.com/p/session/test_001", result.Value.PortalUrl);
    Assert.NotNull(gateway.LastRequest);
    Assert.Equal(SubscriptionProvider.Stripe, gateway.LastRequest!.Provider);
    Assert.Equal("cus_portal_001", gateway.LastRequest.ExternalCustomerId.Value);
    Assert.Equal("/conta", gateway.LastRequest.ReturnPath);
    Assert.StartsWith($"portal:{userId:N}:/conta:", gateway.LastRequest.IdempotencyKey);
  }

  [Fact]
  public async Task ExecuteAsync_normalizes_trailing_slash_and_uses_short_idempotency_window()
  {
    var clock = new FixedClockProvider(BaseNow);
    var subRepo = new InMemorySubRepo();
    var customerRepo = new InMemoryCustomerRepo();
    var gateway = new CapturingPortalGateway();
    var command = new CreateCustomerPortalSessionCommand(subRepo, customerRepo, gateway, clock);
    var userId = Guid.NewGuid();

    await customerRepo.UpsertAsync(BillingCustomer.Create(
      userId,
      SubscriptionProvider.Stripe,
      ExternalCustomerId.Create("cus_portal_002").Value,
      BaseNow.AddDays(-5)).Value);

    var first = await command.ExecuteAsync(userId, "/assistente/");
    var firstKey = gateway.LastRequest!.IdempotencyKey;

    clock.Advance(TimeSpan.FromSeconds(20));
    await command.ExecuteAsync(userId, "/assistente");
    var secondKey = gateway.LastRequest!.IdempotencyKey;

    clock.Advance(TimeSpan.FromSeconds(60));
    await command.ExecuteAsync(userId, "/assistente");
    var thirdKey = gateway.LastRequest!.IdempotencyKey;

    Assert.True(first.IsSuccess);
    Assert.Equal("/assistente", gateway.LastRequest.ReturnPath);
    Assert.Equal(firstKey, secondKey);
    Assert.NotEqual(firstKey, thirdKey);
  }

  [Fact]
  public async Task ExecuteAsync_propagates_gateway_failure()
  {
    var command = BuildCommand(out _, out var customerRepo, out var gateway);
    var userId = Guid.NewGuid();
    await customerRepo.UpsertAsync(BillingCustomer.Create(
      userId,
      SubscriptionProvider.Stripe,
      ExternalCustomerId.Create("cus_portal_003").Value,
      BaseNow.AddDays(-5)).Value);

    gateway.NextResult = Result.Failure<PaymentCustomerPortalSessionResult>(SubscriptionErrors.PortalCreationFailed);

    var result = await command.ExecuteAsync(userId, "/conta");

    Assert.True(result.IsFailure);
    Assert.Equal(SubscriptionErrors.PortalCreationFailed.Code, result.Error.Code);
  }

  private static CreateCustomerPortalSessionCommand BuildCommand(
    out InMemorySubRepo subRepo,
    out InMemoryCustomerRepo customerRepo,
    out CapturingPortalGateway gateway)
  {
    subRepo = new InMemorySubRepo();
    customerRepo = new InMemoryCustomerRepo();
    gateway = new CapturingPortalGateway();
    return new CreateCustomerPortalSessionCommand(
      subRepo,
      customerRepo,
      gateway,
      new FixedClockProvider(BaseNow));
  }

  private sealed class FixedClockProvider(DateTimeOffset initial) : TimeProvider
  {
    private DateTimeOffset _now = initial;
    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan delta) => _now = _now.Add(delta);
  }

  private sealed class CapturingPortalGateway : IPaymentCustomerPortalGateway
  {
    public CreateCustomerPortalSessionRequest? LastRequest { get; private set; }

    public Result<PaymentCustomerPortalSessionResult> NextResult { get; set; } =
      Result.Success(new PaymentCustomerPortalSessionResult(
        SubscriptionProvider.Stripe,
        BillingPortalUrl.Create("https://billing.stripe.com/p/session/test_001").Value));

    public Task<Result<PaymentCustomerPortalSessionResult>> CreatePortalSessionAsync(
      CreateCustomerPortalSessionRequest request,
      CancellationToken cancellationToken = default)
    {
      LastRequest = request;
      return Task.FromResult(NextResult);
    }
  }

  private sealed class InMemorySubRepo : ISubscriptionRepository
  {
    private readonly List<Subscription> _items = [];

    public Task<Subscription?> GetLatestByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
      Task.FromResult(_items.Where(s => s.UserId == userId).OrderByDescending(s => s.UpdatedAtUtc).FirstOrDefault());

    public Task<Subscription?> GetByExternalIdAsync(SubscriptionProvider provider, ExternalSubscriptionId externalSubscriptionId, CancellationToken cancellationToken = default) =>
      Task.FromResult(_items.FirstOrDefault(s => s.Provider == provider && s.ExternalSubscriptionId == externalSubscriptionId));

    public Task<Result> UpsertAsync(Subscription subscription, CancellationToken cancellationToken = default)
    {
      _items.RemoveAll(s => s.Id == subscription.Id);
      _items.Add(subscription);
      return Task.FromResult(Result.Success());
    }

    public Task<bool> HasProcessedWebhookEventAsync(SubscriptionProvider provider, string externalEventId, CancellationToken cancellationToken = default) =>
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

    public Task<IReadOnlyDictionary<Guid, Subscription>> GetLatestByUserIdsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyDictionary<Guid, Subscription>>(new Dictionary<Guid, Subscription>());

    public Task<IReadOnlyList<Guid>> FindUserIdsByLatestFilterAsync(SubscriptionStatus? status, SubscriptionProvider? provider, CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyList<Guid>>([]);

    public Task<IReadOnlyList<Guid>> ListAllUserIdsWithSubscriptionAsync(CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyList<Guid>>([]);

    public Task<IReadOnlyList<ProcessedWebhookRecord>> ListRecentWebhooksByUserIdAsync(Guid userId, int limit, CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyList<ProcessedWebhookRecord>>([]);
  }

  private sealed class InMemoryCustomerRepo : IBillingCustomerRepository
  {
    private readonly List<BillingCustomer> _items = [];

    public Task<BillingCustomer?> GetByUserAsync(Guid userId, SubscriptionProvider provider, CancellationToken cancellationToken = default) =>
      Task.FromResult(_items.FirstOrDefault(c => c.UserId == userId && c.Provider == provider));

    public Task<BillingCustomer?> GetByExternalCustomerIdAsync(SubscriptionProvider provider, ExternalCustomerId externalCustomerId, CancellationToken cancellationToken = default) =>
      Task.FromResult(_items.FirstOrDefault(c => c.Provider == provider && c.ExternalCustomerId == externalCustomerId));

    public Task<Result> UpsertAsync(BillingCustomer customer, CancellationToken cancellationToken = default)
    {
      _items.RemoveAll(c => c.Id == customer.Id);
      _items.Add(customer);
      return Task.FromResult(Result.Success());
    }
  }
}
