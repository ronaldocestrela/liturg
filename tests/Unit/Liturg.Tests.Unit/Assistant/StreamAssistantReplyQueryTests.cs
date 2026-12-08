using System.Runtime.CompilerServices;
using Liturg.Modules.Assistant.Application.Chat;
using Liturg.Modules.Assistant.Application.Knowledge;
using Liturg.Modules.Assistant.Application.Options;
using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.Modules.Assistant.Domain.Knowledge;
using Liturg.SharedKernel;
using Microsoft.Extensions.AI;
using AiChatMessage = Microsoft.Extensions.AI.ChatMessage;

namespace Liturg.Tests.Unit.Assistant;

/// <summary>
/// Testes unitários da orquestração RAG conversacional em duas fases (PrepareAsync + StreamAsync), cotas e fail-closed.
/// </summary>
public sealed class StreamAssistantReplyQueryTests
{
  private static readonly DateTimeOffset FixedNow = new(2026, 12, 8, 16, 0, 0, TimeSpan.Zero);

  /// <summary>
  /// Garante bloqueio pré-stream com Forbidden quando o usuário não possui assinatura ativa.
  /// </summary>
  [Fact]
  public async Task PrepareAsync_returns_forbidden_when_subscription_is_inactive()
  {
    var userId = Guid.NewGuid();
    var repo = new ChatSessionUseCasesTests.InMemoryChatSessionRepository();
    var session = ChatSession.Create(userId, null, FixedNow).Value;
    await repo.CreateAsync(session);

    var sut = BuildSut(hasActiveSubscription: false, repo: repo);
    var result = await sut.PrepareAsync(userId, session.Id, "O que é a Eucaristia?");

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.Forbidden, result.Error.ErrorType);
  }

  /// <summary>
  /// Garante bloqueio pré-stream com RateLimit (429) quando a cota diária de mensagens ou mensal de tokens é excedida.
  /// </summary>
  [Fact]
  public async Task PrepareAsync_returns_rate_limit_when_daily_or_monthly_quota_exceeded()
  {
    var userId = Guid.NewGuid();
    var repo = new ChatSessionUseCasesTests.InMemoryChatSessionRepository
    {
      DailyMessageCountOverride = 50
    };
    var session = ChatSession.Create(userId, null, FixedNow).Value;
    await repo.CreateAsync(session);

    var sut = BuildSut(hasActiveSubscription: true, repo: repo);
    var dailyBlocked = await sut.PrepareAsync(userId, session.Id, "O que diz o CIC 1324?");

    Assert.True(dailyBlocked.IsFailure);
    Assert.Equal(ErrorType.RateLimit, dailyBlocked.Error.ErrorType);
    Assert.Equal(ChatErrors.DailyMessageQuotaExceeded.Code, dailyBlocked.Error.Code);

    repo.DailyMessageCountOverride = 1;
    repo.MonthlyTokensUsedOverride = 200_000;

    var monthlyBlocked = await sut.PrepareAsync(userId, session.Id, "O que diz o CIC 1324?");
    Assert.True(monthlyBlocked.IsFailure);
    Assert.Equal(ErrorType.RateLimit, monthlyBlocked.Error.ErrorType);
    Assert.Equal(ChatErrors.MonthlyTokenQuotaExceeded.Code, monthlyBlocked.Error.Code);
  }

  /// <summary>
  /// Garante abstenção fail-closed sem acionar o IChatClient quando nenhum trecho oficial suficiente é recuperado.
  /// </summary>
  [Fact]
  public async Task StreamAsync_abstains_fail_closed_without_calling_llm_when_no_hits_found()
  {
    var userId = Guid.NewGuid();
    var repo = new ChatSessionUseCasesTests.InMemoryChatSessionRepository();
    var session = ChatSession.Create(userId, null, FixedNow).Value;
    await repo.CreateAsync(session);

    var fakeChat = new FakeChatClient(["Nunca deveria ser chamado"]);
    var sut = BuildSut(
      hasActiveSubscription: true,
      repo: repo,
      searchHits: [],
      chatClient: fakeChat);

    var prepared = await sut.PrepareAsync(userId, session.Id, "Qual a cotação do dólar hoje?");
    Assert.True(prepared.IsSuccess);

    var events = await CollectEventsAsync(sut.StreamAsync(prepared.Value));

    Assert.Equal(0, fakeChat.StreamingCallCount);
    Assert.Equal(3, events.Count);
    Assert.Equal(AssistantStreamEvent.DeltaEvent, events[0].EventType);
    Assert.Equal(AssistantPromptBuilder.InsufficientGroundAbstentionMessage, events[0].Delta);
    Assert.Equal(AssistantStreamEvent.CitationsEvent, events[1].EventType);
    Assert.Empty(events[1].Citations!);
    Assert.Equal(AssistantStreamEvent.CompletedEvent, events[2].EventType);
    Assert.Equal(0, events[2].TokensUsed);
    Assert.Equal(1, repo.AppendCalls);
  }

  /// <summary>
  /// Garante streaming ordenado (delta -> citations -> completed), persistência e citações verificadas contra os hits recuperados.
  /// </summary>
  [Fact]
  public async Task StreamAsync_streams_deltas_emits_verified_citations_and_persists_exchange()
  {
    var userId = Guid.NewGuid();
    var repo = new ChatSessionUseCasesTests.InMemoryChatSessionRepository();
    var session = ChatSession.Create(userId, null, FixedNow).Value;
    await repo.CreateAsync(session);

    var hit = new KnowledgeSearchHit(
      Guid.NewGuid(),
      KnowledgeSourceType.Catechism,
      "cic:1324",
      "CIC, n. 1324",
      "A Eucaristia é fonte e cume de toda a vida cristã.",
      1.0,
      KnowledgeMatchKind.ExactReference);

    var fakeChat = new FakeChatClient(
      ["A Eucaristia é ", "fonte e cume da vida cristã (cf. CIC, n. 1324)."],
      totalTokens: 185);

    var sut = BuildSut(
      hasActiveSubscription: true,
      repo: repo,
      searchHits: [hit],
      chatClient: fakeChat);

    var prepared = await sut.PrepareAsync(userId, session.Id, "O que diz o CIC 1324?");
    Assert.True(prepared.IsSuccess);

    var events = await CollectEventsAsync(sut.StreamAsync(prepared.Value));

    Assert.Equal(4, events.Count);
    Assert.Equal(AssistantStreamEvent.DeltaEvent, events[0].EventType);
    Assert.Equal("A Eucaristia é ", events[0].Delta);
    Assert.Equal(AssistantStreamEvent.DeltaEvent, events[1].EventType);
    Assert.Equal(AssistantStreamEvent.CitationsEvent, events[2].EventType);
    Assert.Single(events[2].Citations!);
    Assert.Equal("CIC, n. 1324", events[2].Citations![0].CanonicalReference);
    Assert.Equal(AssistantStreamEvent.CompletedEvent, events[3].EventType);
    Assert.Equal(185, events[3].TokensUsed);
    Assert.Equal(1, repo.AppendCalls);
    Assert.Equal(2, session.Messages.Count);
  }

  /// <summary>
  /// Garante que perguntas de acompanhamento acionam a reescrita de consulta usando o histórico recente da sessão.
  /// </summary>
  [Fact]
  public async Task StreamAsync_rewrites_follow_up_query_when_history_exists()
  {
    var userId = Guid.NewGuid();
    var repo = new ChatSessionUseCasesTests.InMemoryChatSessionRepository();
    var session = ChatSession.Create(userId, "Eucaristia", FixedNow).Value;
    session.RecordCompletedExchange(
      "O que a Bíblia diz sobre a Eucaristia?",
      "Jesus se apresenta como o pão vivo (cf. Jo 6,51).",
      [],
      90,
      FixedNow);
    await repo.CreateAsync(session);

    var hit = new KnowledgeSearchHit(
      Guid.NewGuid(),
      KnowledgeSourceType.Catechism,
      "cic:1324",
      "CIC, n. 1324",
      "A Eucaristia é fonte e cume de toda a vida cristã.",
      1.0,
      KnowledgeMatchKind.ExactReference);

    var fakeChat = new FakeChatClient(
      ["Segundo o Catecismo (cf. CIC, n. 1324), a Eucaristia é fonte e cume da vida cristã."],
      rewriteResponse: "O que o CIC 1324 ensina sobre a Eucaristia?",
      totalTokens: 150);

    var sut = BuildSut(
      hasActiveSubscription: true,
      repo: repo,
      searchHits: [hit],
      chatClient: fakeChat);

    var prepared = await sut.PrepareAsync(userId, session.Id, "E o que o Catecismo diz sobre isso?");
    Assert.True(prepared.IsSuccess);

    var events = await CollectEventsAsync(sut.StreamAsync(prepared.Value));

    Assert.Equal(1, fakeChat.RewriteCallCount);
    Assert.Contains(events, e => e.EventType == AssistantStreamEvent.CompletedEvent);
  }

  /// <summary>
  /// Garante que cancelamento cooperativo no meio do stream não persiste resposta parcial (ADR-0035).
  /// </summary>
  [Fact]
  public async Task StreamAsync_does_not_persist_partial_response_when_cancelled()
  {
    var userId = Guid.NewGuid();
    var repo = new ChatSessionUseCasesTests.InMemoryChatSessionRepository();
    var session = ChatSession.Create(userId, null, FixedNow).Value;
    await repo.CreateAsync(session);

    var hit = new KnowledgeSearchHit(
      Guid.NewGuid(),
      KnowledgeSourceType.Catechism,
      "cic:1324",
      "CIC, n. 1324",
      "A Eucaristia é fonte e cume de toda a vida cristã.",
      1.0,
      KnowledgeMatchKind.ExactReference);

    using var cts = new CancellationTokenSource();
    var fakeChat = new FakeChatClient(
      ["Primeiro trecho...", "Segundo trecho que não deve completar"],
      cancelAfterFirstChunk: cts);

    var sut = BuildSut(
      hasActiveSubscription: true,
      repo: repo,
      searchHits: [hit],
      chatClient: fakeChat);

    var prepared = await sut.PrepareAsync(userId, session.Id, "O que diz o CIC 1324?");
    var events = await CollectEventsAsync(sut.StreamAsync(prepared.Value, cts.Token));

    Assert.Single(events);
    Assert.Equal(AssistantStreamEvent.DeltaEvent, events[0].EventType);
    Assert.Equal(0, repo.AppendCalls);
    Assert.Empty(session.Messages);
  }

  /// <summary>
  /// Garante que falha do provedor durante o stream emite evento error estruturado sem persistir resposta parcial.
  /// </summary>
  [Fact]
  public async Task StreamAsync_emits_error_event_and_skips_persistence_when_provider_fails_mid_stream()
  {
    var userId = Guid.NewGuid();
    var repo = new ChatSessionUseCasesTests.InMemoryChatSessionRepository();
    var session = ChatSession.Create(userId, null, FixedNow).Value;
    await repo.CreateAsync(session);

    var hit = new KnowledgeSearchHit(
      Guid.NewGuid(),
      KnowledgeSourceType.Catechism,
      "cic:1324",
      "CIC, n. 1324",
      "A Eucaristia é fonte e cume de toda a vida cristã.",
      1.0,
      KnowledgeMatchKind.ExactReference);

    var fakeChat = new FakeChatClient(["Início..."], throwAfterFirstChunk: true);

    var sut = BuildSut(
      hasActiveSubscription: true,
      repo: repo,
      searchHits: [hit],
      chatClient: fakeChat);

    var prepared = await sut.PrepareAsync(userId, session.Id, "O que diz o CIC 1324?");
    var events = await CollectEventsAsync(sut.StreamAsync(prepared.Value));

    Assert.Equal(2, events.Count);
    Assert.Equal(AssistantStreamEvent.DeltaEvent, events[0].EventType);
    Assert.Equal(AssistantStreamEvent.ErrorEvent, events[1].EventType);
    Assert.Equal(ChatErrors.ChatProviderUnavailable.Code, events[1].ErrorCode);
    Assert.Equal(0, repo.AppendCalls);
  }

  private static StreamAssistantReplyQuery BuildSut(
    bool hasActiveSubscription,
    ChatSessionUseCasesTests.InMemoryChatSessionRepository repo,
    IReadOnlyList<KnowledgeSearchHit>? searchHits = null,
    IChatClient? chatClient = null)
  {
    var options = new AssistantAiOptions
    {
      ChatModel = "gpt-4o-mini",
      EmbeddingModel = "text-embedding-3-small",
      EmbeddingDimensions = 4,
      MinimumSimilarityThreshold = 0.72,
      DailyMessageQuotaPerUser = 50,
      MonthlyTokenQuotaPerUser = 200_000
    };

    var searchRepo = new FakeKnowledgeSearchRepository(searchHits ?? []);
    var embeddingGen = new FakeEmbeddingGenerator(4);
    var searchQuery = new SearchKnowledgeQuery(searchRepo, embeddingGen, options);

    return new StreamAssistantReplyQuery(
      new ChatSessionUseCasesTests.FakeSubscriptionAccessService(hasActiveSubscription),
      repo,
      searchQuery,
      chatClient ?? new FakeChatClient(["Resposta padrão"]),
      options,
      new ChatSessionUseCasesTests.FixedTimeProvider(FixedNow));
  }

  private static async Task<List<AssistantStreamEvent>> CollectEventsAsync(IAsyncEnumerable<AssistantStreamEvent> stream)
  {
    var list = new List<AssistantStreamEvent>();
    await foreach (var item in stream)
    {
      list.Add(item);
    }

    return list;
  }

  private sealed class FakeKnowledgeSearchRepository(IReadOnlyList<KnowledgeSearchHit> hits) : IKnowledgeSearchRepository
  {
    public Task<Result<IReadOnlyList<KnowledgeSearchHit>>> FindByCatechismParagraphsAsync(
      int startParagraph,
      int endParagraph,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(hits));

    public Task<Result<IReadOnlyList<KnowledgeSearchHit>>> FindByBibleReferenceAsync(
      string bookAbbreviation,
      int chapter,
      int? verseStart,
      int? verseEnd,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(hits));

    public Task<Result<IReadOnlyList<KnowledgeSearchHit>>> SearchByVectorAsync(
      ReadOnlyMemory<float> queryVector,
      string embeddingModel,
      int topK,
      double minimumSimilarity,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(hits));
  }

  private sealed class FakeEmbeddingGenerator(int dimensions) : IEmbeddingGenerator<string, Embedding<float>>
  {
    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
      IEnumerable<string> values,
      EmbeddingGenerationOptions? options = null,
      CancellationToken cancellationToken = default)
    {
      var list = values.Select(_ => new Embedding<float>(Enumerable.Repeat(0.5f, dimensions).ToArray())).ToList();
      return Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(list));
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
  }

  private sealed class FakeChatClient(
    IReadOnlyList<string> chunks,
    string? rewriteResponse = null,
    int totalTokens = 100,
    CancellationTokenSource? cancelAfterFirstChunk = null,
    bool throwAfterFirstChunk = false) : IChatClient
  {
    public int StreamingCallCount { get; private set; }

    public int RewriteCallCount { get; private set; }

    public Task<ChatResponse> GetResponseAsync(
      IEnumerable<AiChatMessage> messages,
      ChatOptions? options = null,
      CancellationToken cancellationToken = default)
    {
      RewriteCallCount++;
      return Task.FromResult(
        new ChatResponse(new AiChatMessage(ChatRole.Assistant, rewriteResponse ?? "Consulta reescrita")));
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
      IEnumerable<AiChatMessage> messages,
      ChatOptions? options = null,
      [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
      StreamingCallCount++;
      for (var i = 0; i < chunks.Count; i++)
      {
        cancellationToken.ThrowIfCancellationRequested();
        yield return new ChatResponseUpdate(ChatRole.Assistant, chunks[i]);

        if (i == 0 && cancelAfterFirstChunk is not null)
        {
          cancelAfterFirstChunk.Cancel();
        }

        if (i == 0 && throwAfterFirstChunk)
        {
          throw new HttpRequestException("Simulated provider timeout");
        }

        await Task.Yield();
      }

      var usageUpdate = new ChatResponseUpdate
      {
        Contents = [new UsageContent(new UsageDetails { TotalTokenCount = totalTokens })]
      };
      yield return usageUpdate;
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
  }
}
