using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Infrastructure.Persistence;

/// <summary>
/// Repositório SQL Server (EF Core) append-only para o ledger <c>assistant.LlmUsageEvents</c> (ADR-0043).
/// </summary>
public sealed class SqlLlmUsageEventRepository(AssistantDbContext dbContext) : ILlmUsageEventRepository
{
  /// <inheritdoc />
  public async Task<Result> AppendAsync(LlmUsageEvent usageEvent, CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(usageEvent);

    try
    {
      dbContext.LlmUsageEvents.Add(
        new LlmUsageEventEntity
        {
          Id = usageEvent.Id,
          OccurredAtUtc = usageEvent.OccurredAtUtc,
          UserId = usageEvent.UserId,
          SessionId = usageEvent.SessionId,
          Provider = usageEvent.Provider,
          ChatModel = usageEvent.ChatModel,
          EmbeddingModel = usageEvent.EmbeddingModel,
          InputTokens = usageEvent.InputTokens,
          OutputTokens = usageEvent.OutputTokens,
          EmbeddingTokens = usageEvent.EmbeddingTokens,
          TotalTokens = usageEvent.TotalTokens,
          EstimatedCostUsd = usageEvent.EstimatedCostUsd,
          RetrievalMs = usageEvent.RetrievalMs,
          TtftMs = usageEvent.TtftMs,
          TotalMs = usageEvent.TotalMs,
          HitsCount = usageEvent.HitsCount,
          Outcome = usageEvent.Outcome,
          AnomalyFlags = usageEvent.AnomalyFlags,
          ErrorCode = usageEvent.ErrorCode
        });

      await dbContext.SaveChangesAsync(cancellationToken);
      return Result.Success();
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      return Result.Failure(ChatErrors.PersistenceFailure);
    }
  }
}
