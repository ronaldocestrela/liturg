using System.Text.Json;
using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.Modules.Assistant.Domain.Knowledge;
using Liturg.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Assistant.Infrastructure.Persistence;

/// <summary>
/// Repositório SQL Server (EF Core) para persistência de sessões, mensagens e apuração de cotas do Assistente.
/// </summary>
public sealed class SqlChatSessionRepository(AssistantDbContext dbContext) : IChatSessionRepository
{
  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  /// <inheritdoc />
  public async Task<Result> CreateAsync(ChatSession session, CancellationToken cancellationToken = default)
  {
    try
    {
      dbContext.ChatSessions.Add(
        new ChatSessionEntity
        {
          Id = session.Id,
          UserId = session.UserId,
          Title = session.Title,
          CreatedAtUtc = session.CreatedAtUtc,
          LastMessageAtUtc = session.LastMessageAtUtc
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

  /// <inheritdoc />
  public async Task<Result<IReadOnlyList<ChatSessionSummary>>> ListByUserAsync(
    Guid userId,
    int limit,
    CancellationToken cancellationToken = default)
  {
    try
    {
      var items = await dbContext.ChatSessions
        .AsNoTracking()
        .Where(s => s.UserId == userId)
        .OrderByDescending(s => s.LastMessageAtUtc)
        .Take(limit)
        .Select(s => new ChatSessionSummary(
          s.Id,
          s.Title,
          s.CreatedAtUtc,
          s.LastMessageAtUtc,
          s.Messages.Count))
        .ToListAsync(cancellationToken);

      return Result.Success<IReadOnlyList<ChatSessionSummary>>(items);
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      return Result.Failure<IReadOnlyList<ChatSessionSummary>>(ChatErrors.PersistenceFailure);
    }
  }

  /// <inheritdoc />
  public async Task<Result<ChatSession?>> GetByIdWithMessagesAsync(
    Guid sessionId,
    Guid userId,
    CancellationToken cancellationToken = default)
  {
    try
    {
      var entity = await dbContext.ChatSessions
        .AsNoTracking()
        .Include(s => s.Messages.OrderBy(m => m.CreatedAtUtc))
        .FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, cancellationToken);

      if (entity is null)
      {
        return Result.Success<ChatSession?>(null);
      }

      var messages = entity.Messages
        .OrderBy(m => m.CreatedAtUtc)
        .Select(ToDomainMessage)
        .ToList();

      var domainSession = ChatSession.Reconstitute(
        entity.Id,
        entity.UserId,
        entity.Title,
        entity.CreatedAtUtc,
        entity.LastMessageAtUtc,
        messages);

      return Result.Success<ChatSession?>(domainSession);
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      return Result.Failure<ChatSession?>(ChatErrors.PersistenceFailure);
    }
  }

  /// <inheritdoc />
  public async Task<Result> AppendExchangeAsync(
    ChatSession session,
    ChatMessage userMessage,
    ChatMessage assistantMessage,
    CancellationToken cancellationToken = default)
  {
    try
    {
      var entity = await dbContext.ChatSessions
        .FirstOrDefaultAsync(s => s.Id == session.Id && s.UserId == session.UserId, cancellationToken);

      if (entity is null)
      {
        return Result.Failure(ChatErrors.SessionNotFound);
      }

      entity.Title = session.Title;
      entity.LastMessageAtUtc = session.LastMessageAtUtc;

      dbContext.ChatMessages.Add(ToEntity(userMessage));
      dbContext.ChatMessages.Add(ToEntity(assistantMessage));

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

  /// <inheritdoc />
  public async Task<Result<bool>> DeleteAsync(
    Guid sessionId,
    Guid userId,
    CancellationToken cancellationToken = default)
  {
    try
    {
      var entity = await dbContext.ChatSessions
        .FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, cancellationToken);

      if (entity is null)
      {
        return Result.Success(false);
      }

      dbContext.ChatSessions.Remove(entity);
      await dbContext.SaveChangesAsync(cancellationToken);
      return Result.Success(true);
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      return Result.Failure<bool>(ChatErrors.PersistenceFailure);
    }
  }

  /// <inheritdoc />
  public async Task<Result<AssistantUsageSummary>> GetUsageSummaryAsync(
    Guid userId,
    DateTimeOffset dayStartUtc,
    DateTimeOffset monthStartUtc,
    CancellationToken cancellationToken = default)
  {
    try
    {
      // ADR-0043: cotas são apuradas exclusivamente sobre o ledger imutável assistant.LlmUsageEvents,
      // evitando reset de cota quando o usuário exclui sessões conversacionais.
      var quotaOutcomes = LlmUsageOutcomes.QuotaCountedOutcomes;

      var dailyCount = await dbContext.LlmUsageEvents
        .AsNoTracking()
        .CountAsync(
          e => e.UserId == userId
               && quotaOutcomes.Contains(e.Outcome)
               && e.OccurredAtUtc >= dayStartUtc,
          cancellationToken);

      var monthlyTokens = await dbContext.LlmUsageEvents
        .AsNoTracking()
        .Where(e => e.UserId == userId
                    && quotaOutcomes.Contains(e.Outcome)
                    && e.OccurredAtUtc >= monthStartUtc)
        .SumAsync(e => (long?)e.TotalTokens, cancellationToken) ?? 0L;

      return Result.Success(new AssistantUsageSummary(dailyCount, monthlyTokens));
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      return Result.Failure<AssistantUsageSummary>(ChatErrors.PersistenceFailure);
    }
  }

  private static ChatMessageEntity ToEntity(ChatMessage message)
  {
    var serialized = message.Citations.Count == 0
      ? "[]"
      : JsonSerializer.Serialize(
        message.Citations.Select(c => new PersistedCitation(
          c.ChunkId,
          c.SourceType.ToCanonicalCode(),
          c.CanonicalReference,
          c.Excerpt,
          c.RelevanceScore)),
        JsonOptions);

    return new ChatMessageEntity
    {
      Id = message.Id,
      SessionId = message.SessionId,
      UserId = message.UserId,
      Role = message.Role.ToCanonicalCode(),
      Content = message.Content,
      CitationsJson = serialized,
      TokensUsed = message.TokensUsed,
      CreatedAtUtc = message.CreatedAtUtc
    };
  }

  private static ChatMessage ToDomainMessage(ChatMessageEntity entity)
  {
    var citations = DeserializeCitations(entity.CitationsJson);
    return ChatMessage.Reconstitute(
      entity.Id,
      entity.SessionId,
      entity.UserId,
      ChatMessageRoleExtensions.ParseCanonicalCode(entity.Role),
      entity.Content,
      citations,
      entity.TokensUsed,
      entity.CreatedAtUtc);
  }

  private static IReadOnlyList<SourceCitation> DeserializeCitations(string json)
  {
    if (string.IsNullOrWhiteSpace(json) || string.Equals(json, "[]", StringComparison.Ordinal))
    {
      return [];
    }

    try
    {
      var persisted = JsonSerializer.Deserialize<List<PersistedCitation>>(json, JsonOptions);
      if (persisted is null || persisted.Count == 0)
      {
        return [];
      }

      var result = new List<SourceCitation>(persisted.Count);
      foreach (var item in persisted)
      {
        var sourceType = string.Equals(item.SourceType, "CIC", StringComparison.OrdinalIgnoreCase)
          ? KnowledgeSourceType.Catechism
          : KnowledgeSourceType.Bible;

        var citation = SourceCitation.Create(
          item.ChunkId,
          sourceType,
          item.CanonicalReference,
          item.Excerpt,
          item.RelevanceScore);

        if (citation.IsSuccess)
        {
          result.Add(citation.Value);
        }
      }

      return result;
    }
    catch (JsonException)
    {
      return [];
    }
  }

  private sealed record PersistedCitation(
    Guid ChunkId,
    string SourceType,
    string CanonicalReference,
    string Excerpt,
    double RelevanceScore);
}
