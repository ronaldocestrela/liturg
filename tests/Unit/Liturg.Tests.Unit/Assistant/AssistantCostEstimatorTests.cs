using Liturg.Modules.Assistant.Domain.Chat;

namespace Liturg.Tests.Unit.Assistant;

/// <summary>
/// Testes unitários da estimativa determinística de custos de inferência e detecção de anomalias de consumo (ADR-0040).
/// </summary>
public sealed class AssistantCostEstimatorTests
{
  /// <summary>
  /// Garante que o custo estimado em USD é calculado com precisão determinística a partir de tokens de entrada e saída.
  /// </summary>
  [Fact]
  public void EstimateUsd_computes_cost_from_input_and_output_tokens()
  {
    // 1.000 tokens de entrada a $0.50/1M = $0.000500; 500 tokens de saída a $1.50/1M = $0.000750 -> total $0.001250
    var cost = AssistantCostEstimator.EstimateUsd(
      inputTokens: 1_000,
      outputTokens: 500,
      inputCostPerMillionUsd: 0.50m,
      outputCostPerMillionUsd: 1.50m);

    Assert.Equal(0.001250m, cost);
  }

  /// <summary>
  /// Garante que valores negativos ou tarifas zeradas nunca resultam em custo negativo.
  /// </summary>
  [Fact]
  public void EstimateUsd_clamps_negative_inputs_to_zero()
  {
    var cost = AssistantCostEstimator.EstimateUsd(-100, -50, -1m, -2m);
    Assert.Equal(0m, cost);
  }

  /// <summary>
  /// Garante que anomalias de cota diária, cota mensal e custo por requisição sejam detectadas quando atingem os limiares configurados.
  /// </summary>
  [Fact]
  public void EvaluateAnomalies_detects_daily_monthly_and_request_cost_thresholds()
  {
    var anomalies = AssistantCostEstimator.EvaluateAnomalies(
      dailyMessagesAfterRequest: 40,
      dailyMessageQuota: 50,
      dailyWarningRatio: 0.80,
      monthlyTokensAfterRequest: 160_000,
      monthlyTokenQuota: 200_000,
      monthlyWarningRatio: 0.80,
      estimatedRequestCostUsd: 0.06m,
      requestCostWarningThresholdUsd: 0.05m);

    Assert.Contains(AssistantAnomalyKinds.DailyQuotaHighUsage, anomalies);
    Assert.Contains(AssistantAnomalyKinds.MonthlyQuotaHighUsage, anomalies);
    Assert.Contains(AssistantAnomalyKinds.HighRequestCost, anomalies);
  }

  /// <summary>
  /// Garante que uso dentro dos parâmetros normais não dispara alertas de anomalia.
  /// </summary>
  [Fact]
  public void EvaluateAnomalies_returns_empty_when_usage_is_normal()
  {
    var anomalies = AssistantCostEstimator.EvaluateAnomalies(
      dailyMessagesAfterRequest: 5,
      dailyMessageQuota: 50,
      dailyWarningRatio: 0.80,
      monthlyTokensAfterRequest: 10_000,
      monthlyTokenQuota: 200_000,
      monthlyWarningRatio: 0.80,
      estimatedRequestCostUsd: 0.002m,
      requestCostWarningThresholdUsd: 0.05m);

    Assert.Empty(anomalies);
  }
}
