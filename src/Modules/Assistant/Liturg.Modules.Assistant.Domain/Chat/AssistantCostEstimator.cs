namespace Liturg.Modules.Assistant.Domain.Chat;

/// <summary>
/// Códigos canônicos de anomalias de consumo ou custo detectadas no módulo Assistant (ADR-0040).
/// </summary>
public static class AssistantAnomalyKinds
{
  /// <summary>
  /// Assinante atingiu ou ultrapassou o limiar de alerta da cota diária de mensagens.
  /// </summary>
  public const string DailyQuotaHighUsage = "daily_quota_high_usage";

  /// <summary>
  /// Assinante atingiu ou ultrapassou o limiar de alerta da cota mensal de tokens.
  /// </summary>
  public const string MonthlyQuotaHighUsage = "monthly_quota_high_usage";

  /// <summary>
  /// Custo estimado de uma única requisição ultrapassou o limiar de alerta configurado.
  /// </summary>
  public const string HighRequestCost = "high_request_cost";
}

/// <summary>
/// Regras puras para cálculo determinístico de custo estimado em USD e detecção de anomalias de consumo (ADR-0040).
/// </summary>
public static class AssistantCostEstimator
{
  private const decimal OneMillion = 1_000_000m;

  /// <summary>
  /// Calcula o custo estimado em dólares americanos (USD) a partir dos tokens de entrada e saída e das tarifas por milhão de tokens.
  /// </summary>
  /// <param name="inputTokens">Quantidade de tokens de entrada (prompt + contexto recuperado).</param>
  /// <param name="outputTokens">Quantidade de tokens de saída gerados pelo modelo.</param>
  /// <param name="inputCostPerMillionUsd">Tarifa em USD por 1 milhão de tokens de entrada.</param>
  /// <param name="outputCostPerMillionUsd">Tarifa em USD por 1 milhão de tokens de saída.</param>
  /// <returns>Custo estimado em USD arredondado em até 6 casas decimais.</returns>
  public static decimal EstimateUsd(
    int inputTokens,
    int outputTokens,
    decimal inputCostPerMillionUsd,
    decimal outputCostPerMillionUsd)
  {
    var safeInputTokens = Math.Max(0, inputTokens);
    var safeOutputTokens = Math.Max(0, outputTokens);
    var safeInputRate = Math.Max(0m, inputCostPerMillionUsd);
    var safeOutputRate = Math.Max(0m, outputCostPerMillionUsd);

    var inputCost = (safeInputTokens / OneMillion) * safeInputRate;
    var outputCost = (safeOutputTokens / OneMillion) * safeOutputRate;
    return Math.Round(inputCost + outputCost, 6, MidpointRounding.AwayFromZero);
  }

  /// <summary>
  /// Calcula o custo estimado em dólares americanos (USD) incluindo tokens de entrada, saída e embeddings (ADR-0043).
  /// </summary>
  /// <param name="inputTokens">Quantidade de tokens de entrada (prompt + contexto recuperado).</param>
  /// <param name="outputTokens">Quantidade de tokens de saída gerados pelo modelo.</param>
  /// <param name="embeddingTokens">Quantidade de tokens consumidos na vetorização da consulta.</param>
  /// <param name="inputCostPerMillionUsd">Tarifa em USD por 1 milhão de tokens de entrada.</param>
  /// <param name="outputCostPerMillionUsd">Tarifa em USD por 1 milhão de tokens de saída.</param>
  /// <param name="embeddingCostPerMillionUsd">Tarifa em USD por 1 milhão de tokens de embedding.</param>
  /// <returns>Custo estimado total em USD arredondado em até 6 casas decimais.</returns>
  public static decimal EstimateUsd(
    int inputTokens,
    int outputTokens,
    int embeddingTokens,
    decimal inputCostPerMillionUsd,
    decimal outputCostPerMillionUsd,
    decimal embeddingCostPerMillionUsd)
  {
    var safeInputTokens = Math.Max(0, inputTokens);
    var safeOutputTokens = Math.Max(0, outputTokens);
    var safeEmbeddingTokens = Math.Max(0, embeddingTokens);
    var safeInputRate = Math.Max(0m, inputCostPerMillionUsd);
    var safeOutputRate = Math.Max(0m, outputCostPerMillionUsd);
    var safeEmbeddingRate = Math.Max(0m, embeddingCostPerMillionUsd);

    var inputCost = (safeInputTokens / OneMillion) * safeInputRate;
    var outputCost = (safeOutputTokens / OneMillion) * safeOutputRate;
    var embeddingCost = (safeEmbeddingTokens / OneMillion) * safeEmbeddingRate;
    return Math.Round(inputCost + outputCost + embeddingCost, 6, MidpointRounding.AwayFromZero);
  }

  /// <summary>
  /// Avalia se o consumo após a requisição atingiu algum limiar de anomalia para emissão de alerta operacional.
  /// </summary>
  /// <param name="dailyMessagesAfterRequest">Total de mensagens do usuário no dia UTC atual após a requisição.</param>
  /// <param name="dailyMessageQuota">Cota diária configurada de mensagens por usuário.</param>
  /// <param name="dailyWarningRatio">Razão (0 a 1) a partir da qual um alerta de uso diário é emitido.</param>
  /// <param name="monthlyTokensAfterRequest">Total de tokens do usuário no mês UTC atual após a requisição.</param>
  /// <param name="monthlyTokenQuota">Cota mensal configurada de tokens por usuário.</param>
  /// <param name="monthlyWarningRatio">Razão (0 a 1) a partir da qual um alerta de uso mensal é emitido.</param>
  /// <param name="estimatedRequestCostUsd">Custo estimado em USD da requisição atual.</param>
  /// <param name="requestCostWarningThresholdUsd">Limiar de custo em USD por requisição para disparo de alerta.</param>
  /// <returns>Lista de códigos de anomalia detectados (vazia quando o uso está dentro do esperado).</returns>
  public static IReadOnlyList<string> EvaluateAnomalies(
    int dailyMessagesAfterRequest,
    int dailyMessageQuota,
    double dailyWarningRatio,
    long monthlyTokensAfterRequest,
    long monthlyTokenQuota,
    double monthlyWarningRatio,
    decimal estimatedRequestCostUsd,
    decimal requestCostWarningThresholdUsd)
  {
    var anomalies = new List<string>(3);

    if (dailyMessageQuota > 0 && dailyWarningRatio > 0.0)
    {
      var ratio = (double)Math.Max(0, dailyMessagesAfterRequest) / dailyMessageQuota;
      if (ratio >= dailyWarningRatio)
      {
        anomalies.Add(AssistantAnomalyKinds.DailyQuotaHighUsage);
      }
    }

    if (monthlyTokenQuota > 0 && monthlyWarningRatio > 0.0)
    {
      var ratio = (double)Math.Max(0, monthlyTokensAfterRequest) / monthlyTokenQuota;
      if (ratio >= monthlyWarningRatio)
      {
        anomalies.Add(AssistantAnomalyKinds.MonthlyQuotaHighUsage);
      }
    }

    if (requestCostWarningThresholdUsd > 0m && estimatedRequestCostUsd >= requestCostWarningThresholdUsd)
    {
      anomalies.Add(AssistantAnomalyKinds.HighRequestCost);
    }

    return anomalies;
  }
}
