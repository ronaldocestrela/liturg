using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Subscriptions.Application;

/// <summary>
/// Implementação do contrato administrativo de assinaturas exposto ao Backoffice (ADR-0041 e ADR-0044).
/// </summary>
public sealed class SubscriptionAdminService(
  ISubscriptionRepository repository,
  TimeProvider? timeProvider = null) : ISubscriptionAdminService
{
  private const string DefaultManualPlanCode = "manual_courtesy";
  private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

  private static readonly Error InvalidStatusFilter = new(
    "subscriptions.invalid_status",
    "Status de assinatura inválido. Utilize Active, GracePeriod, Canceled, Expired, Revoked ou None.",
    ErrorType.Validation);

  private static readonly Error PeriodEndMustBeFuture = new(
    "subscriptions.period_end_must_be_future",
    "A data de término da assinatura manual deve estar no futuro.",
    ErrorType.Validation);

  /// <inheritdoc />
  public async Task<Result<IReadOnlyDictionary<Guid, SubscriptionAdminSummary>>> GetLatestByUserIdsAsync(
    IReadOnlyCollection<Guid> userIds,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(userIds);
    if (userIds.Count == 0)
    {
      return Result.Success<IReadOnlyDictionary<Guid, SubscriptionAdminSummary>>(
        new Dictionary<Guid, SubscriptionAdminSummary>());
    }

    var nowUtc = _timeProvider.GetUtcNow();
    var latestMap = await repository.GetLatestByUserIdsAsync(userIds, cancellationToken);
    var mapped = latestMap.ToDictionary(
      kv => kv.Key,
      kv => ToSummary(kv.Value, nowUtc));

    return Result.Success<IReadOnlyDictionary<Guid, SubscriptionAdminSummary>>(mapped);
  }

  /// <inheritdoc />
  public async Task<Result<SubscriptionUserFilterMatch>> FindUserIdsByFilterAsync(
    string? subscriptionStatus,
    string? provider,
    CancellationToken cancellationToken = default)
  {
    var isNoneStatus = string.Equals(subscriptionStatus?.Trim(), "none", StringComparison.OrdinalIgnoreCase);

    SubscriptionStatus? parsedStatus = null;
    if (!string.IsNullOrWhiteSpace(subscriptionStatus) && !isNoneStatus)
    {
      if (!Enum.TryParse<SubscriptionStatus>(subscriptionStatus.Trim(), ignoreCase: true, out var statusVal)
          || !Enum.IsDefined(statusVal))
      {
        return Result.Failure<SubscriptionUserFilterMatch>(InvalidStatusFilter);
      }

      parsedStatus = statusVal;
    }

    SubscriptionProvider? parsedProvider = null;
    if (!string.IsNullOrWhiteSpace(provider))
    {
      var providerResult = SubscriptionProviderParser.Parse(provider);
      if (providerResult.IsFailure)
      {
        return Result.Failure<SubscriptionUserFilterMatch>(providerResult.Error);
      }

      parsedProvider = providerResult.Value;
    }

    if (isNoneStatus)
    {
      if (parsedProvider.HasValue)
      {
        return Result.Success(new SubscriptionUserFilterMatch(false, []));
      }

      var usersWithAny = await repository.ListAllUserIdsWithSubscriptionAsync(cancellationToken);
      return Result.Success(new SubscriptionUserFilterMatch(true, usersWithAny));
    }

    var matchingIds = await repository.FindUserIdsByLatestFilterAsync(parsedStatus, parsedProvider, cancellationToken);
    return Result.Success(new SubscriptionUserFilterMatch(false, matchingIds));
  }

  /// <inheritdoc />
  public async Task<Result<SubscriptionAdminDetail>> GetUserSubscriptionDetailAsync(
    Guid userId,
    int webhookLimit = 20,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<SubscriptionAdminDetail>(SubscriptionErrors.InvalidUserId);
    }

    var safeLimit = Math.Clamp(webhookLimit, 1, 100);
    var nowUtc = _timeProvider.GetUtcNow();
    var latest = await repository.GetLatestByUserIdAsync(userId, cancellationToken);
    var webhooks = await repository.ListRecentWebhooksByUserIdAsync(userId, safeLimit, cancellationToken);

    var mappedWebhooks = webhooks
      .Select(w => new SubscriptionAdminWebhookEvent(
        w.Provider.ToString(),
        w.ExternalEventId,
        w.EventType,
        w.ProcessedAtUtc))
      .ToList();

    return Result.Success(new SubscriptionAdminDetail(
      latest is null ? null : ToSummary(latest, nowUtc),
      mappedWebhooks));
  }

  /// <inheritdoc />
  public async Task<Result<SubscriptionAdminSummary>> ApplyManualOverrideAsync(
    Guid userId,
    ManualSubscriptionOverrideRequest request,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(request);

    if (userId == Guid.Empty)
    {
      return Result.Failure<SubscriptionAdminSummary>(SubscriptionErrors.InvalidUserId);
    }

    if (string.IsNullOrWhiteSpace(request.Status)
        || !Enum.TryParse<SubscriptionStatus>(request.Status.Trim(), ignoreCase: true, out var targetStatus)
        || !Enum.IsDefined(targetStatus))
    {
      return Result.Failure<SubscriptionAdminSummary>(InvalidStatusFilter);
    }

    var nowUtc = _timeProvider.GetUtcNow();

    if (targetStatus == SubscriptionStatus.Revoked)
    {
      var latest = await repository.GetLatestByUserIdAsync(userId, cancellationToken);
      if (latest is null)
      {
        return Result.Failure<SubscriptionAdminSummary>(SubscriptionErrors.NotFound);
      }

      latest.Revoke(nowUtc);
      var revokePersist = await repository.UpsertAsync(latest, cancellationToken);
      if (revokePersist.IsFailure)
      {
        return Result.Failure<SubscriptionAdminSummary>(revokePersist.Error);
      }

      return Result.Success(ToSummary(latest, nowUtc));
    }

    var planCodeRaw = string.IsNullOrWhiteSpace(request.PlanCode) ? DefaultManualPlanCode : request.PlanCode;
    var planCodeResult = PlanCode.Create(planCodeRaw);
    if (planCodeResult.IsFailure)
    {
      return Result.Failure<SubscriptionAdminSummary>(planCodeResult.Error);
    }

    var periodEnd = request.CurrentPeriodEndUtc?.ToUniversalTime();
    if (targetStatus is SubscriptionStatus.Active or SubscriptionStatus.GracePeriod or SubscriptionStatus.Canceled)
    {
      if (!periodEnd.HasValue || periodEnd.Value <= nowUtc)
      {
        return Result.Failure<SubscriptionAdminSummary>(PeriodEndMustBeFuture);
      }
    }

    var effectivePeriodEnd = periodEnd ?? nowUtc;
    var periodResult = SubscriptionPeriod.Create(effectivePeriodEnd);
    if (periodResult.IsFailure)
    {
      return Result.Failure<SubscriptionAdminSummary>(periodResult.Error);
    }

    var manualExternalId = ExternalSubscriptionId.Create($"manual:{userId:N}").Value;
    var existingManual = await repository.GetByExternalIdAsync(
      SubscriptionProvider.Manual,
      manualExternalId,
      cancellationToken);

    Subscription subscription;
    if (existingManual is not null)
    {
      var syncResult = existingManual.SyncFromProvider(
        planCodeResult.Value,
        targetStatus,
        periodResult.Value,
        nowUtc);

      if (syncResult.IsFailure)
      {
        return Result.Failure<SubscriptionAdminSummary>(syncResult.Error);
      }

      subscription = existingManual;
    }
    else
    {
      var createdResult = Subscription.Create(
        userId,
        planCodeResult.Value,
        targetStatus,
        SubscriptionProvider.Manual,
        manualExternalId,
        periodResult.Value,
        nowUtc);

      if (createdResult.IsFailure)
      {
        return Result.Failure<SubscriptionAdminSummary>(createdResult.Error);
      }

      subscription = createdResult.Value;
    }

    var upsertResult = await repository.UpsertAsync(subscription, cancellationToken);
    if (upsertResult.IsFailure)
    {
      return Result.Failure<SubscriptionAdminSummary>(upsertResult.Error);
    }

    return Result.Success(ToSummary(subscription, nowUtc));
  }

  private static SubscriptionAdminSummary ToSummary(Subscription sub, DateTimeOffset nowUtc) =>
    new(
      sub.Id,
      sub.UserId,
      sub.HasActiveAccessAt(nowUtc),
      sub.PlanCode.Value,
      sub.Status.ToString(),
      sub.Provider.ToString(),
      sub.ExternalSubscriptionId.Value,
      sub.CurrentPeriodEndUtc,
      sub.UpdatedAtUtc);
}
