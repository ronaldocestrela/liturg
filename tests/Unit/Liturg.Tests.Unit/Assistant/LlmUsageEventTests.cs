using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Assistant;

/// <summary>
/// Testes unitários das regras puras do ledger imutável <see cref="LlmUsageEvent"/> e custo com embeddings (ADR-0043).
/// </summary>
public sealed class LlmUsageEventTests
{
  private static readonly DateTimeOffset FixedNow = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

  /// <summary>
  /// Garante criação válida de evento completo com normalização de campos e formatação de anomalias.
  /// </summary>
  [Fact]
  public void Create_returns_success_for_valid_completed_event()
  {
    var userId = Guid.NewGuid();
    var sessionId = Guid.NewGuid();

    var result = LlmUsageEvent.Create(
      occurredAtUtc: FixedNow,
      userId: userId,
      sessionId: sessionId,
      provider: " openai ",
      chatModel: " gpt-4o-mini ",
      embeddingModel: " text-embedding-3-small ",
      inputTokens: 1200,
      outputTokens: 300,
      embeddingTokens: 45,
      totalTokens: 1545,
      estimatedCostUsd: 0.000512m,
      retrievalMs: 42.5,
      ttftMs: 185.2,
      totalMs: 920.8,
      hitsCount: 4,
      outcome: LlmUsageOutcomes.Completed,
      anomalyFlags: [AssistantAnomalyKinds.DailyQuotaHighUsage, AssistantAnomalyKinds.HighRequestCost],
      errorCode: null);

    Assert.True(result.IsSuccess);
    var evt = result.Value;
    Assert.NotEqual(Guid.Empty, evt.Id);
    Assert.Equal(FixedNow, evt.OccurredAtUtc);
    Assert.Equal(userId, evt.UserId);
    Assert.Equal(sessionId, evt.SessionId);
    Assert.Equal("openai", evt.Provider);
    Assert.Equal("gpt-4o-mini", evt.ChatModel);
    Assert.Equal("text-embedding-3-small", evt.EmbeddingModel);
    Assert.Equal(1200, evt.InputTokens);
    Assert.Equal(300, evt.OutputTokens);
    Assert.Equal(45, evt.EmbeddingTokens);
    Assert.Equal(1545, evt.TotalTokens);
    Assert.Equal(0.000512m, evt.EstimatedCostUsd);
    Assert.Equal(42.5, evt.RetrievalMs);
    Assert.Equal(185.2, evt.TtftMs);
    Assert.Equal(920.8, evt.TotalMs);
    Assert.Equal(4, evt.HitsCount);
    Assert.Equal(LlmUsageOutcomes.Completed, evt.Outcome);
    Assert.Equal("daily_quota_high_usage,high_request_cost", evt.AnomalyFlags);
    Assert.Null(evt.ErrorCode);
  }

  /// <summary>
  /// Garante rejeição determinística com Result.Failure quando UserId é vazio, Outcome é inválido ou contadores são negativos.
  /// </summary>
  [Fact]
  public void Create_returns_validation_failure_for_invalid_inputs()
  {
    var emptyUser = LlmUsageEvent.Create(
      FixedNow, Guid.Empty, null, null, null, null,
      0, 0, 0, 0, 0m, 0, null, 0, 0, LlmUsageOutcomes.RejectedQuota);
    Assert.True(emptyUser.IsFailure);
    Assert.Equal(ErrorType.Validation, emptyUser.Error.ErrorType);

    var invalidOutcome = LlmUsageEvent.Create(
      FixedNow, Guid.NewGuid(), null, null, null, null,
      0, 0, 0, 0, 0m, 0, null, 0, 0, "unknown_outcome");
    Assert.True(invalidOutcome.IsFailure);
    Assert.Equal(ChatErrors.InvalidUsageEvent.Code, invalidOutcome.Error.Code);

    var negativeTokens = LlmUsageEvent.Create(
      FixedNow, Guid.NewGuid(), null, null, null, null,
      -1, 0, 0, 0, 0m, 0, null, 0, 0, LlmUsageOutcomes.Completed);
    Assert.True(negativeTokens.IsFailure);
    Assert.Equal(ChatErrors.InvalidUsageEvent.Code, negativeTokens.Error.Code);
  }

  /// <summary>
  /// Garante que apenas completed e abstention contabilizam cota diária e mensal do assinante.
  /// </summary>
  [Theory]
  [InlineData(LlmUsageOutcomes.Completed, true)]
  [InlineData(LlmUsageOutcomes.Abstention, true)]
  [InlineData(LlmUsageOutcomes.RejectedInjection, false)]
  [InlineData(LlmUsageOutcomes.RejectedQuota, false)]
  [InlineData(LlmUsageOutcomes.RejectedSubscription, false)]
  [InlineData(LlmUsageOutcomes.ProviderError, false)]
  [InlineData(LlmUsageOutcomes.Cancelled, false)]
  public void CountsTowardQuota_matches_policy_per_outcome(string outcome, bool expected)
  {
    Assert.True(LlmUsageOutcomes.IsValid(outcome));
    Assert.Equal(expected, LlmUsageOutcomes.CountsTowardQuota(outcome));
  }

  /// <summary>
  /// Garante que EstimateUsd com embeddings soma corretamente entrada, saída e embeddings arredondado em 6 casas.
  /// </summary>
  [Fact]
  public void EstimateUsd_includes_embedding_tokens_cost()
  {
    var cost = AssistantCostEstimator.EstimateUsd(
      inputTokens: 1_000_000,
      outputTokens: 500_000,
      embeddingTokens: 2_000_000,
      inputCostPerMillionUsd: 0.15m,
      outputCostPerMillionUsd: 0.60m,
      embeddingCostPerMillionUsd: 0.02m);

    // 0.15 + 0.30 + 0.04 = 0.49
    Assert.Equal(0.49m, cost);
  }
}
