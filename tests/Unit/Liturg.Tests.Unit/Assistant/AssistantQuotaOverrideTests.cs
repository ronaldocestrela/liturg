using Liturg.Modules.Assistant.Application.Chat;
using Liturg.Modules.Assistant.Application.Knowledge;
using Liturg.Modules.Assistant.Application.Options;
using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.Modules.Assistant.Domain.Knowledge;
using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.SharedKernel;
using Microsoft.Extensions.AI;

namespace Liturg.Tests.Unit.Assistant;

/// <summary>
/// Testes unitários de overrides temporários de cota LLM e enforcement em <see cref="StreamAssistantReplyQuery"/> (ADR-0044).
/// </summary>
public sealed class AssistantQuotaOverrideTests
{
  private static readonly DateTimeOffset BaseNow = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

  [Fact]
  public async Task SetQuotaOverride_updates_effective_limits_and_clears_when_both_null()
  {
    var repo = new InMemoryQuotaOverrideRepository
    {
      Metrics = new AssistantUserOperationalMetrics(SessionCount: 3, DailyMessageCount: 10, MonthlyTokensUsed: 12_000, MonthlyEstimatedCostUsd: 0.12m)
    };
    var options = new AssistantAiOptions { DailyMessageQuotaPerUser = 50, MonthlyTokenQuotaPerUser = 200_000 };
    var clock = new MutableClock(BaseNow);
    var service = new AssistantQuotaOverrideService(repo, options, clock);
    var userId = Guid.NewGuid();
    var actorId = Guid.NewGuid();

    var applied = await service.SetQuotaOverrideAsync(
      userId,
      new SetAssistantQuotaOverrideRequest(120, 500_000, BaseNow.AddDays(7), "Aumento temporário de suporte", actorId));

    Assert.True(applied.IsSuccess);
    Assert.Equal(120, applied.Value.EffectiveDailyMessageQuota);
    Assert.Equal(500_000, applied.Value.EffectiveMonthlyTokenQuota);
    Assert.NotNull(applied.Value.ActiveOverride);

    // Após expiração, retorna automaticamente aos limites padrão.
    clock.Advance(TimeSpan.FromDays(8));
    var afterExpiry = await service.GetUserQuotaAndUsageAsync(userId);
    Assert.True(afterExpiry.IsSuccess);
    Assert.Equal(50, afterExpiry.Value.EffectiveDailyMessageQuota);
    Assert.Equal(200_000, afterExpiry.Value.EffectiveMonthlyTokenQuota);
    Assert.Null(afterExpiry.Value.ActiveOverride);

    // Limpeza explícita (ambos nulos) remove o override.
    var cleared = await service.SetQuotaOverrideAsync(
      userId,
      new SetAssistantQuotaOverrideRequest(null, null, null, "Restaurar padrão", actorId));
    Assert.True(cleared.IsSuccess);
    Assert.Null(cleared.Value.ActiveOverride);
  }

  [Fact]
  public async Task StreamAssistantReplyQuery_PrepareAsync_respects_active_quota_override()
  {
    var userId = Guid.NewGuid();
    var session = ChatSession.Create(userId, "Dúvida catequética", BaseNow).Value;
    var options = new AssistantAiOptions { DailyMessageQuotaPerUser = 5, MonthlyTokenQuotaPerUser = 10_000 };
    var clock = new MutableClock(BaseNow);

    var quotaRepo = new InMemoryQuotaOverrideRepository();
    var sessionRepo = new StubChatSessionRepository(session, new AssistantUsageSummary(DailyMessageCount: 5, MonthlyTokensUsed: 2_000));
    var query = new StreamAssistantReplyQuery(
      new ActiveSubStub(),
      sessionRepo,
      new SearchKnowledgeQuery(new StubSearchRepo(), new StubEmbeddingGenerator(), options),
      new StubChatClient(),
      options,
      clock,
      quotaOverrideRepository: quotaRepo);

    // Sem override: 5 mensagens já atingiram a cota padrão de 5 -> bloqueado.
    var blocked = await query.PrepareAsync(userId, session.Id, "O que diz o Catecismo sobre a graça?");
    Assert.True(blocked.IsFailure);
    Assert.Equal(ChatErrors.DailyMessageQuotaExceeded.Code, blocked.Error.Code);

    // Com override ativo para 20 mensagens/dia -> liberado.
    var ov = LlmQuotaOverride.Create(userId, 20, null, BaseNow.AddHours(6), "Suporte", BaseNow, Guid.NewGuid()).Value;
    await quotaRepo.UpsertAsync(ov);

    var allowed = await query.PrepareAsync(userId, session.Id, "O que diz o Catecismo sobre a graça?");
    Assert.True(allowed.IsSuccess);

    // Após expirar o override -> volta a bloquear pela cota padrão de 5.
    clock.Advance(TimeSpan.FromHours(7));
    var blockedAgain = await query.PrepareAsync(userId, session.Id, "O que diz o Catecismo sobre a graça?");
    Assert.True(blockedAgain.IsFailure);
    Assert.Equal(ChatErrors.DailyMessageQuotaExceeded.Code, blockedAgain.Error.Code);
  }

  private sealed class MutableClock(DateTimeOffset now) : TimeProvider
  {
    private DateTimeOffset _now = now;
    public void Advance(TimeSpan delta) => _now = _now.Add(delta);
    public override DateTimeOffset GetUtcNow() => _now;
  }

  private sealed class InMemoryQuotaOverrideRepository : IAssistantQuotaOverrideRepository
  {
    private readonly Dictionary<Guid, LlmQuotaOverride> _items = [];
    public AssistantUserOperationalMetrics Metrics { get; set; } = new(0, 0, 0, 0m);

    public Task<Result<LlmQuotaOverride?>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(_items.TryGetValue(userId, out var ov) ? ov : null));

    public Task<Result> UpsertAsync(LlmQuotaOverride quotaOverride, CancellationToken cancellationToken = default)
    {
      _items[quotaOverride.UserId] = quotaOverride;
      return Task.FromResult(Result.Success());
    }

    public Task<Result<bool>> DeleteByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(_items.Remove(userId)));

    public Task<Result<AssistantUserOperationalMetrics>> GetUserOperationalMetricsAsync(
      Guid userId,
      DateTimeOffset dayStartUtc,
      DateTimeOffset monthStartUtc,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(Metrics));
  }

  private sealed class ActiveSubStub : ISubscriptionAccessService
  {
    public Task<Result<SubscriptionAccessDto>> HasActiveSubscriptionAsync(Guid userId, CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(new SubscriptionAccessDto(true, "liturg_mensal", BaseNow.AddDays(30))));
  }

  private sealed class StubChatSessionRepository(ChatSession session, AssistantUsageSummary usage) : IChatSessionRepository
  {
    public Task<Result> CreateAsync(ChatSession s, CancellationToken ct = default) => Task.FromResult(Result.Success());
    public Task<Result<IReadOnlyList<ChatSessionSummary>>> ListByUserAsync(Guid userId, int limit, CancellationToken ct = default) =>
      Task.FromResult(Result.Success<IReadOnlyList<ChatSessionSummary>>([]));
    public Task<Result<ChatSession?>> GetByIdWithMessagesAsync(Guid sessionId, Guid userId, CancellationToken ct = default) =>
      Task.FromResult(Result.Success<ChatSession?>(session));
    public Task<Result> AppendExchangeAsync(
      ChatSession s,
      Liturg.Modules.Assistant.Domain.Chat.ChatMessage u,
      Liturg.Modules.Assistant.Domain.Chat.ChatMessage a,
      CancellationToken ct = default) =>
      Task.FromResult(Result.Success());
    public Task<Result<bool>> DeleteAsync(Guid sessionId, Guid userId, CancellationToken ct = default) =>
      Task.FromResult(Result.Success(true));
    public Task<Result<AssistantUsageSummary>> GetUsageSummaryAsync(Guid userId, DateTimeOffset d, DateTimeOffset m, CancellationToken ct = default) =>
      Task.FromResult(Result.Success(usage));
  }

  private sealed class StubEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
  {
    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
      IEnumerable<string> values,
      EmbeddingGenerationOptions? options = null,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(new GeneratedEmbeddings<Embedding<float>>([new Embedding<float>(new float[4])]));
    public object? GetService(Type serviceType, object? serviceKey = null) => null;
    public void Dispose() { }
  }

  private sealed class StubSearchRepo : IKnowledgeSearchRepository
  {
    public Task<Result<IReadOnlyList<KnowledgeSearchHit>>> FindByCatechismParagraphsAsync(
      int startParagraph,
      int endParagraph,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success<IReadOnlyList<KnowledgeSearchHit>>([]));
    public Task<Result<IReadOnlyList<KnowledgeSearchHit>>> FindByBibleReferenceAsync(
      string bookAbbreviation,
      int chapter,
      int? verseStart,
      int? verseEnd,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success<IReadOnlyList<KnowledgeSearchHit>>([]));
    public Task<Result<IReadOnlyList<KnowledgeSearchHit>>> SearchByVectorAsync(
      ReadOnlyMemory<float> queryVector,
      string embeddingModel,
      int topK,
      double minimumSimilarity,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success<IReadOnlyList<KnowledgeSearchHit>>([]));
  }

  private sealed class StubChatClient : IChatClient
  {
    public Task<ChatResponse> GetResponseAsync(
      IEnumerable<Microsoft.Extensions.AI.ChatMessage> messages,
      ChatOptions? options = null,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(new ChatResponse(new Microsoft.Extensions.AI.ChatMessage(ChatRole.Assistant, "ok")));
    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
      IEnumerable<Microsoft.Extensions.AI.ChatMessage> messages,
      ChatOptions? options = null,
      [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
      await Task.CompletedTask;
      yield break;
    }
    public object? GetService(Type serviceType, object? serviceKey = null) => null;
    public void Dispose() { }
  }
}
