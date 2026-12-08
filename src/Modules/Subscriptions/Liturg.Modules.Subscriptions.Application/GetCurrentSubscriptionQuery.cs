using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Subscriptions.Application;

/// <summary>
/// Consulta o estado atual da assinatura de um usuário autenticado.
/// </summary>
public sealed class GetCurrentSubscriptionQuery(
  ISubscriptionRepository repository,
  TimeProvider timeProvider)
{
  /// <summary>
  /// Executa a consulta de status da assinatura do usuário.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com <see cref="CurrentSubscriptionDto"/> ou erro de validação.</returns>
  public async Task<Result<CurrentSubscriptionDto>> ExecuteAsync(
    Guid userId,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<CurrentSubscriptionDto>(SubscriptionErrors.InvalidUserId);
    }

    var subscription = await repository.GetLatestByUserIdAsync(userId, cancellationToken);
    if (subscription is null)
    {
      return Result.Success(CurrentSubscriptionDto.None());
    }

    return Result.Success(CurrentSubscriptionDto.FromDomain(subscription, timeProvider.GetUtcNow()));
  }
}
