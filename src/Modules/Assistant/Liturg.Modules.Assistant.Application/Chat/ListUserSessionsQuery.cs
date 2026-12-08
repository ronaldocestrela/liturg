using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Application.Chat;

/// <summary>
/// Caso de uso para listar o histórico de sessões conversacionais do assinante.
/// </summary>
public sealed class ListUserSessionsQuery(
  ISubscriptionAccessService subscriptionAccessService,
  IChatSessionRepository sessionRepository)
{
  /// <summary>
  /// Limite padrão de sessões retornadas por consulta.
  /// </summary>
  public const int DefaultLimit = 50;

  /// <summary>
  /// Retorna as sessões do usuário autenticado ordenadas pela interação mais recente.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="limit">Limite máximo de sessões (1 a 100).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com a lista de resumos das sessões.</returns>
  public async Task<Result<IReadOnlyList<ChatSessionSummaryDto>>> ExecuteAsync(
    Guid userId,
    int limit = DefaultLimit,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<IReadOnlyList<ChatSessionSummaryDto>>(ChatErrors.InvalidUserId);
    }

    var accessResult = await subscriptionAccessService.HasActiveSubscriptionAsync(userId, cancellationToken);
    if (accessResult.IsFailure)
    {
      return Result.Failure<IReadOnlyList<ChatSessionSummaryDto>>(accessResult.Error);
    }

    if (!accessResult.Value.HasActiveAccess)
    {
      return Result.Failure<IReadOnlyList<ChatSessionSummaryDto>>(ChatErrors.InactiveSubscription);
    }

    var clampedLimit = Math.Clamp(limit, 1, 100);
    var listResult = await sessionRepository.ListByUserAsync(userId, clampedLimit, cancellationToken);
    if (listResult.IsFailure)
    {
      return Result.Failure<IReadOnlyList<ChatSessionSummaryDto>>(listResult.Error);
    }

    return Result.Success<IReadOnlyList<ChatSessionSummaryDto>>(
      listResult.Value.Select(ChatSessionSummaryDto.FromDomain).ToArray());
  }
}
