using System.Text;
using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Application.Chat;

/// <summary>
/// Caso de uso síncrono (não-streaming) para envio de pergunta ao Assistente reutilizando a orquestração RAG de <see cref="StreamAssistantReplyQuery"/>.
/// </summary>
public sealed class AskAssistantCommand(StreamAssistantReplyQuery streamQuery)
{
  /// <summary>
  /// Executa a validação pré-stream, aguarda a conclusão integral da resposta e retorna o DTO consolidado.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="sessionId">Identificador da sessão conversacional.</param>
  /// <param name="question">Pergunta enviada pelo assinante.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com a resposta consolidada ou erro previsível.</returns>
  public async Task<Result<AssistantReplyDto>> ExecuteAsync(
    Guid userId,
    Guid sessionId,
    string? question,
    CancellationToken cancellationToken = default)
  {
    var preparedResult = await streamQuery.PrepareAsync(userId, sessionId, question, cancellationToken);
    if (preparedResult.IsFailure)
    {
      return Result.Failure<AssistantReplyDto>(preparedResult.Error);
    }

    var contentBuilder = new StringBuilder();
    IReadOnlyList<SourceCitationDto> citations = [];
    Guid? messageId = null;
    var tokensUsed = 0;
    var sessionTitle = preparedResult.Value.Session.Title;

    await foreach (var evt in streamQuery.StreamAsync(preparedResult.Value, cancellationToken))
    {
      switch (evt.EventType)
      {
        case AssistantStreamEvent.DeltaEvent when !string.IsNullOrEmpty(evt.Delta):
          contentBuilder.Append(evt.Delta);
          break;
        case AssistantStreamEvent.CitationsEvent when evt.Citations is not null:
          citations = evt.Citations;
          break;
        case AssistantStreamEvent.CompletedEvent:
          messageId = evt.MessageId;
          tokensUsed = evt.TokensUsed ?? 0;
          sessionTitle = evt.SessionTitle ?? sessionTitle;
          break;
        case AssistantStreamEvent.ErrorEvent:
          return Result.Failure<AssistantReplyDto>(
            new Error(
              evt.ErrorCode ?? ChatErrors.ChatProviderUnavailable.Code,
              evt.ErrorMessage ?? ChatErrors.ChatProviderUnavailable.Message,
              ErrorType.ExternalFailure));
      }
    }

    if (messageId is null)
    {
      return Result.Failure<AssistantReplyDto>(ChatErrors.ChatProviderUnavailable);
    }

    return Result.Success(
      new AssistantReplyDto(
        sessionId,
        sessionTitle,
        messageId.Value,
        contentBuilder.ToString(),
        citations,
        tokensUsed));
  }
}
