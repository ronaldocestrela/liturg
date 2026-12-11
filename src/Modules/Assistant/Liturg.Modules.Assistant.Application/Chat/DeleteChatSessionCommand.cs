using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Application.Chat;

/// <summary>
/// Caso de uso para exclusão de uma sessão conversacional do assinante.
/// </summary>
public sealed class DeleteChatSessionCommand(
  ISubscriptionAccessService subscriptionAccessService,
  IChatSessionRepository sessionRepository)
{
  /// <summary>
  /// Exclui a sessão solicitada caso pertença ao assinante autenticado.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="sessionId">Identificador da sessão a excluir.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result"/> indicando sucesso ou <see cref="ChatErrors.SessionNotFound"/>.</returns>
  public async Task<Result> ExecuteAsync(
    Guid userId,
    Guid sessionId,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure(ChatErrors.InvalidUserId);
    }

    var accessResult = await subscriptionAccessService.HasActiveSubscriptionAsync(userId, cancellationToken);
    if (accessResult.IsFailure)
    {
      return Result.Failure(accessResult.Error);
    }

    if (!accessResult.Value.HasActiveAccess)
    {
      return Result.Failure(ChatErrors.InactiveSubscription);
    }

    if (sessionId == Guid.Empty)
    {
      return Result.Failure(ChatErrors.SessionNotFound);
    }

    var deletedResult = await sessionRepository.DeleteAsync(sessionId, userId, cancellationToken);
    if (deletedResult.IsFailure)
    {
      return Result.Failure(deletedResult.Error);
    }

    return deletedResult.Value
      ? Result.Success()
      : Result.Failure(ChatErrors.SessionNotFound);
  }
}
