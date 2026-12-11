using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Application.Chat;

/// <summary>
/// Caso de uso para criação de uma nova sessão conversacional do assinante com o Assistente.
/// </summary>
public sealed class CreateChatSessionCommand(
  ISubscriptionAccessService subscriptionAccessService,
  IChatSessionRepository sessionRepository,
  TimeProvider timeProvider)
{
  /// <summary>
  /// Valida a assinatura ativa do usuário, cria a sessão e a persiste no SQL Server.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="title">Título opcional inicial da conversa.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com o resumo da sessão criada ou erro previsível.</returns>
  public async Task<Result<ChatSessionSummaryDto>> ExecuteAsync(
    Guid userId,
    string? title = null,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<ChatSessionSummaryDto>(ChatErrors.InvalidUserId);
    }

    var accessResult = await subscriptionAccessService.HasActiveSubscriptionAsync(userId, cancellationToken);
    if (accessResult.IsFailure)
    {
      return Result.Failure<ChatSessionSummaryDto>(accessResult.Error);
    }

    if (!accessResult.Value.HasActiveAccess)
    {
      return Result.Failure<ChatSessionSummaryDto>(ChatErrors.InactiveSubscription);
    }

    var sessionResult = ChatSession.Create(userId, title, timeProvider.GetUtcNow());
    if (sessionResult.IsFailure)
    {
      return Result.Failure<ChatSessionSummaryDto>(sessionResult.Error);
    }

    var saveResult = await sessionRepository.CreateAsync(sessionResult.Value, cancellationToken);
    if (saveResult.IsFailure)
    {
      return Result.Failure<ChatSessionSummaryDto>(saveResult.Error);
    }

    return Result.Success(ChatSessionSummaryDto.FromSession(sessionResult.Value));
  }
}
