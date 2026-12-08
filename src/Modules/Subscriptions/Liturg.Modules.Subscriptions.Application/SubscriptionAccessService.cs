using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Subscriptions.Application;

/// <summary>
/// Implementação padrão de <see cref="ISubscriptionAccessService"/> apoiada pelo repositório de assinaturas (ADR-0034).
/// </summary>
public sealed class SubscriptionAccessService(
  ISubscriptionRepository repository,
  TimeProvider timeProvider) : ISubscriptionAccessService
{
  /// <inheritdoc />
  public async Task<Result<SubscriptionAccessDto>> HasActiveSubscriptionAsync(
    Guid userId,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<SubscriptionAccessDto>(SubscriptionErrors.InvalidUserId);
    }

    var subscription = await repository.GetLatestByUserIdAsync(userId, cancellationToken);
    if (subscription is null)
    {
      return Result.Success(new SubscriptionAccessDto(false, null, null));
    }

    var utcNow = timeProvider.GetUtcNow();
    var hasActiveAccess = subscription.HasActiveAccessAt(utcNow);

    return Result.Success(new SubscriptionAccessDto(
      hasActiveAccess,
      hasActiveAccess ? subscription.PlanCode.Value : null,
      hasActiveAccess ? subscription.CurrentPeriodEndUtc : null));
  }
}
