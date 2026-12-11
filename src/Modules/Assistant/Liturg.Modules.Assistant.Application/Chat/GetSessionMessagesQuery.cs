using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Application.Chat;

/// <summary>
/// Caso de uso para recuperar as mensagens e citações verificáveis de uma sessão específica do assinante.
/// </summary>
public sealed class GetSessionMessagesQuery(
  ISubscriptionAccessService subscriptionAccessService,
  IChatSessionRepository sessionRepository)
{
  /// <summary>
  /// Carrega a sessão solicitada com todas as suas mensagens, garantindo isolamento por usuário.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="sessionId">Identificador da sessão.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com os detalhes da sessão ou <see cref="ChatErrors.SessionNotFound"/>.</returns>
  public async Task<Result<ChatSessionDetailDto>> ExecuteAsync(
    Guid userId,
    Guid sessionId,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<ChatSessionDetailDto>(ChatErrors.InvalidUserId);
    }

    var accessResult = await subscriptionAccessService.HasActiveSubscriptionAsync(userId, cancellationToken);
    if (accessResult.IsFailure)
    {
      return Result.Failure<ChatSessionDetailDto>(accessResult.Error);
    }

    if (!accessResult.Value.HasActiveAccess)
    {
      return Result.Failure<ChatSessionDetailDto>(ChatErrors.InactiveSubscription);
    }

    if (sessionId == Guid.Empty)
    {
      return Result.Failure<ChatSessionDetailDto>(ChatErrors.SessionNotFound);
    }

    var sessionResult = await sessionRepository.GetByIdWithMessagesAsync(sessionId, userId, cancellationToken);
    if (sessionResult.IsFailure)
    {
      return Result.Failure<ChatSessionDetailDto>(sessionResult.Error);
    }

    if (sessionResult.Value is null || !sessionResult.Value.BelongsTo(userId))
    {
      return Result.Failure<ChatSessionDetailDto>(ChatErrors.SessionNotFound);
    }

    return Result.Success(ChatSessionDetailDto.FromDomain(sessionResult.Value));
  }
}
