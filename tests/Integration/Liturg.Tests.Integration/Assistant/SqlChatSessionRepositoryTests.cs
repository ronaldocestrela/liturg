using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.Modules.Assistant.Domain.Knowledge;
using Liturg.Modules.Assistant.Infrastructure.Persistence;
using Liturg.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Tests.Integration.Assistant;

/// <summary>
/// Testes de integração do repositório SqlChatSessionRepository contra o SQL Server 2025 (schema assistant).
/// </summary>
[Collection(nameof(SqlIntegrationCollection))]
public sealed class SqlChatSessionRepositoryTests(SqlServerFixture sql)
{
  /// <summary>
  /// Garante criação, adição de troca com citações, listagem ordenada, cálculo de cotas e exclusão em cascata.
  /// </summary>
  [Fact]
  public async Task Repository_persists_sessions_exchanges_citations_usage_and_cascades_delete()
  {
    await using var db = CreateDbContext();
    await db.Database.MigrateAsync();

    var repo = new SqlChatSessionRepository(db);
    var ledgerRepo = new SqlLlmUsageEventRepository(db);
    var userId = Guid.NewGuid();
    var now = new DateTimeOffset(2026, 12, 8, 17, 0, 0, TimeSpan.Zero);

    var session = ChatSession.Create(userId, null, now).Value;
    var createResult = await repo.CreateAsync(session);
    Assert.True(createResult.IsSuccess);

    var citation = SourceCitation.FromSearchHit(
      new KnowledgeSearchHit(
        Guid.NewGuid(),
        KnowledgeSourceType.Catechism,
        "cic:1324",
        "CIC, n. 1324",
        "A Eucaristia é fonte e cume de toda a vida cristã.",
        1.0,
        KnowledgeMatchKind.ExactReference)).Value;

    var exchange = session.RecordCompletedExchange(
      "O que diz o CIC 1324?",
      "A Eucaristia é fonte e cume de toda a vida cristã (cf. CIC, n. 1324).",
      [citation],
      tokensUsed: 320,
      nowUtc: now.AddMinutes(1)).Value;

    var appendResult = await repo.AppendExchangeAsync(session, exchange.UserMessage, exchange.AssistantMessage);
    Assert.True(appendResult.IsSuccess);

    var usageEvent = LlmUsageEvent.Create(
      occurredAtUtc: now.AddMinutes(1),
      userId: userId,
      sessionId: session.Id,
      provider: "openai",
      chatModel: "gpt-4o-mini",
      embeddingModel: "text-embedding-3-small",
      inputTokens: 200,
      outputTokens: 100,
      embeddingTokens: 20,
      totalTokens: 320,
      estimatedCostUsd: 0.000120m,
      retrievalMs: 30.0,
      ttftMs: 120.0,
      totalMs: 650.0,
      hitsCount: 1,
      outcome: LlmUsageOutcomes.Completed).Value;
    Assert.True((await ledgerRepo.AppendAsync(usageEvent)).IsSuccess);

    // Eventos rejeitados também ficam no ledger, mas não consomem cota.
    var rejectedEvent = LlmUsageEvent.Create(
      occurredAtUtc: now.AddMinutes(2),
      userId: userId,
      sessionId: session.Id,
      provider: "openai",
      chatModel: "gpt-4o-mini",
      embeddingModel: "text-embedding-3-small",
      inputTokens: 0,
      outputTokens: 0,
      embeddingTokens: 0,
      totalTokens: 0,
      estimatedCostUsd: 0m,
      retrievalMs: 0,
      ttftMs: null,
      totalMs: 0,
      hitsCount: 0,
      outcome: LlmUsageOutcomes.RejectedInjection,
      errorCode: ChatErrors.PromptInjectionDetected.Code).Value;
    Assert.True((await ledgerRepo.AppendAsync(rejectedEvent)).IsSuccess);

    var loaded = await repo.GetByIdWithMessagesAsync(session.Id, userId);
    Assert.True(loaded.IsSuccess);
    Assert.NotNull(loaded.Value);
    Assert.Equal("O que diz o CIC 1324?", loaded.Value!.Title);
    Assert.Equal(2, loaded.Value.Messages.Count);
    Assert.Single(loaded.Value.Messages[1].Citations);
    Assert.Equal("CIC, n. 1324", loaded.Value.Messages[1].Citations[0].CanonicalReference);
    Assert.Equal(320, loaded.Value.Messages[1].TokensUsed);

    var list = await repo.ListByUserAsync(userId, 20);
    Assert.True(list.IsSuccess);
    Assert.Single(list.Value);
    Assert.Equal(2, list.Value[0].MessageCount);

    var usage = await repo.GetUsageSummaryAsync(
      userId,
      dayStartUtc: new DateTimeOffset(2026, 12, 8, 0, 0, 0, TimeSpan.Zero),
      monthStartUtc: new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
    Assert.True(usage.IsSuccess);
    Assert.Equal(1, usage.Value.DailyMessageCount);
    Assert.Equal(320, usage.Value.MonthlyTokensUsed);

    var deleted = await repo.DeleteAsync(session.Id, userId);
    Assert.True(deleted.IsSuccess);
    Assert.True(deleted.Value);

    var remainingMessages = await db.ChatMessages.CountAsync(m => m.SessionId == session.Id);
    Assert.Equal(0, remainingMessages);

    // ADR-0043: excluir a sessão preserva integralmente assistant.LlmUsageEvents e a cota do assinante.
    var remainingLedger = await db.LlmUsageEvents.CountAsync(e => e.SessionId == session.Id);
    Assert.Equal(2, remainingLedger);

    var usageAfterDelete = await repo.GetUsageSummaryAsync(
      userId,
      dayStartUtc: new DateTimeOffset(2026, 12, 8, 0, 0, 0, TimeSpan.Zero),
      monthStartUtc: new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
    Assert.True(usageAfterDelete.IsSuccess);
    Assert.Equal(1, usageAfterDelete.Value.DailyMessageCount);
    Assert.Equal(320, usageAfterDelete.Value.MonthlyTokensUsed);
  }

  private AssistantDbContext CreateDbContext()
  {
    var options = new DbContextOptionsBuilder<AssistantDbContext>()
      .UseSqlServer(sql.ConnectionString)
      .Options;
    return new AssistantDbContext(options);
  }
}
