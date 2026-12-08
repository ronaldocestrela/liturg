using Liturg.Modules.Assistant.Application.Chat;
using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Assistant;

/// <summary>
/// Testes unitários dos casos de uso de gerenciamento de sessões conversacionais do Assistente.
/// </summary>
public sealed class ChatSessionUseCasesTests
{
  private static readonly DateTimeOffset FixedNow = new(2026, 12, 8, 15, 30, 0, TimeSpan.Zero);

  /// <summary>
  /// Garante que usuários sem assinatura ativa são bloqueados com ErrorType.Forbidden na criação de sessão.
  /// </summary>
  [Fact]
  public async Task CreateChatSession_denies_user_without_active_subscription()
  {
    var userId = Guid.NewGuid();
    var access = new FakeSubscriptionAccessService(hasActiveAccess: false);
    var repo = new InMemoryChatSessionRepository();
    var command = new CreateChatSessionCommand(access, repo, new FixedTimeProvider(FixedNow));

    var result = await command.ExecuteAsync(userId, "Estudo sobre a Eucaristia");

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.Forbidden, result.Error.ErrorType);
    Assert.Equal(ChatErrors.InactiveSubscription.Code, result.Error.Code);
  }

  /// <summary>
  /// Garante fluxo completo de criar, listar, consultar detalhes e excluir sessão, mantendo isolamento entre usuários.
  /// </summary>
  [Fact]
  public async Task Session_crud_isolates_users_and_deletes_cleanly()
  {
    var ownerId = Guid.NewGuid();
    var otherUserId = Guid.NewGuid();
    var access = new FakeSubscriptionAccessService(hasActiveAccess: true);
    var repo = new InMemoryChatSessionRepository();
    var clock = new FixedTimeProvider(FixedNow);

    var create = new CreateChatSessionCommand(access, repo, clock);
    var list = new ListUserSessionsQuery(access, repo);
    var get = new GetSessionMessagesQuery(access, repo);
    var delete = new DeleteChatSessionCommand(access, repo);

    var created = await create.ExecuteAsync(ownerId, "Dúvidas do Catecismo");
    Assert.True(created.IsSuccess);
    Assert.Equal("Dúvidas do Catecismo", created.Value.Title);

    var ownerList = await list.ExecuteAsync(ownerId);
    Assert.True(ownerList.IsSuccess);
    Assert.Single(ownerList.Value);

    // Outro usuário não consegue visualizar nem excluir a sessão do proprietário.
    var otherGet = await get.ExecuteAsync(otherUserId, created.Value.Id);
    Assert.True(otherGet.IsFailure);
    Assert.Equal(ErrorType.NotFound, otherGet.Error.ErrorType);

    var otherDelete = await delete.ExecuteAsync(otherUserId, created.Value.Id);
    Assert.True(otherDelete.IsFailure);
    Assert.Equal(ErrorType.NotFound, otherDelete.Error.ErrorType);

    var ownerDelete = await delete.ExecuteAsync(ownerId, created.Value.Id);
    Assert.True(ownerDelete.IsSuccess);

    var afterDelete = await get.ExecuteAsync(ownerId, created.Value.Id);
    Assert.True(afterDelete.IsFailure);
    Assert.Equal(ErrorType.NotFound, afterDelete.Error.ErrorType);
  }

  internal sealed class FakeSubscriptionAccessService(bool hasActiveAccess) : ISubscriptionAccessService
  {
    public Task<Result<SubscriptionAccessDto>> HasActiveSubscriptionAsync(
      Guid userId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(
        Result.Success(
          new SubscriptionAccessDto(
            hasActiveAccess,
            hasActiveAccess ? "liturg-premium-mensal" : null,
            hasActiveAccess ? DateTimeOffset.UtcNow.AddDays(30) : null)));
  }

  internal sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
  {
    public override DateTimeOffset GetUtcNow() => utcNow;
  }

  internal sealed class InMemoryChatSessionRepository : IChatSessionRepository
  {
    private readonly Dictionary<Guid, ChatSession> _sessions = [];

    public int DailyMessageCountOverride { get; set; }

    public long MonthlyTokensUsedOverride { get; set; }

    public int AppendCalls { get; private set; }

    public Task<Result> CreateAsync(ChatSession session, CancellationToken cancellationToken = default)
    {
      _sessions[session.Id] = session;
      return Task.FromResult(Result.Success());
    }

    public Task<Result<IReadOnlyList<ChatSessionSummary>>> ListByUserAsync(
      Guid userId,
      int limit,
      CancellationToken cancellationToken = default)
    {
      var items = _sessions.Values
        .Where(s => s.UserId == userId)
        .OrderByDescending(s => s.LastMessageAtUtc)
        .Take(limit)
        .Select(s => new ChatSessionSummary(s.Id, s.Title, s.CreatedAtUtc, s.LastMessageAtUtc, s.Messages.Count))
        .ToArray();

      return Task.FromResult(Result.Success<IReadOnlyList<ChatSessionSummary>>(items));
    }

    public Task<Result<ChatSession?>> GetByIdWithMessagesAsync(
      Guid sessionId,
      Guid userId,
      CancellationToken cancellationToken = default)
    {
      if (_sessions.TryGetValue(sessionId, out var session) && session.UserId == userId)
      {
        return Task.FromResult(Result.Success<ChatSession?>(session));
      }

      return Task.FromResult(Result.Success<ChatSession?>(null));
    }

    public Task<Result> AppendExchangeAsync(
      ChatSession session,
      ChatMessage userMessage,
      ChatMessage assistantMessage,
      CancellationToken cancellationToken = default)
    {
      AppendCalls++;
      _sessions[session.Id] = session;
      return Task.FromResult(Result.Success());
    }

    public Task<Result<bool>> DeleteAsync(
      Guid sessionId,
      Guid userId,
      CancellationToken cancellationToken = default)
    {
      if (_sessions.TryGetValue(sessionId, out var session) && session.UserId == userId)
      {
        _sessions.Remove(sessionId);
        return Task.FromResult(Result.Success(true));
      }

      return Task.FromResult(Result.Success(false));
    }

    public Task<Result<AssistantUsageSummary>> GetUsageSummaryAsync(
      Guid userId,
      DateTimeOffset dayStartUtc,
      DateTimeOffset monthStartUtc,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(
        Result.Success(
          new AssistantUsageSummary(DailyMessageCountOverride, MonthlyTokensUsedOverride)));
  }
}
