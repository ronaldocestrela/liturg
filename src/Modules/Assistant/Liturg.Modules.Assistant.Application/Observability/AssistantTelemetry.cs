using System.Diagnostics.Metrics;

namespace Liturg.Modules.Assistant.Application.Observability;

/// <summary>
/// Instrumentação de métricas nativas do módulo Assistant via <see cref="Meter"/> (ADR-0040).
/// Compatível com OpenTelemetry, Prometheus, Azure Monitor e <c>dotnet-counters</c>.
/// </summary>
public sealed class AssistantTelemetry : IDisposable
{
  /// <summary>
  /// Nome canônico do <see cref="Meter"/> exposto pelo módulo Assistant.
  /// </summary>
  public const string MeterName = "Liturg.Modules.Assistant";

  private readonly Meter _meter;
  private readonly Counter<long> _requestsCounter;
  private readonly Histogram<double> _retrievalDurationMs;
  private readonly Histogram<double> _ttftDurationMs;
  private readonly Histogram<double> _streamDurationMs;
  private readonly Counter<long> _inputTokensCounter;
  private readonly Counter<long> _outputTokensCounter;
  private readonly Counter<double> _estimatedCostUsdCounter;
  private readonly Counter<long> _guardrailsBlockedCounter;
  private readonly Counter<long> _anomaliesCounter;

  /// <summary>
  /// Inicializa os instrumentos de métricas do módulo Assistant.
  /// </summary>
  public AssistantTelemetry()
  {
    _meter = new Meter(MeterName, "1.0.0");

    _requestsCounter = _meter.CreateCounter<long>(
      "liturg.assistant.requests",
      unit: "{request}",
      description: "Total de requisições processadas pelo Assistente por desfecho.");

    _retrievalDurationMs = _meter.CreateHistogram<double>(
      "liturg.assistant.retrieval.duration",
      unit: "ms",
      description: "Latência da busca híbrida (exata + vetorial) no SQL Server.");

    _ttftDurationMs = _meter.CreateHistogram<double>(
      "liturg.assistant.ttft.duration",
      unit: "ms",
      description: "Tempo até o primeiro token (TTFT) emitido pelo modelo gerador.");

    _streamDurationMs = _meter.CreateHistogram<double>(
      "liturg.assistant.stream.duration",
      unit: "ms",
      description: "Duração total da fase de streaming do Assistente.");

    _inputTokensCounter = _meter.CreateCounter<long>(
      "liturg.assistant.tokens.input",
      unit: "{token}",
      description: "Total acumulado de tokens de entrada consumidos pelo Assistente.");

    _outputTokensCounter = _meter.CreateCounter<long>(
      "liturg.assistant.tokens.output",
      unit: "{token}",
      description: "Total acumulado de tokens de saída gerados pelo Assistente.");

    _estimatedCostUsdCounter = _meter.CreateCounter<double>(
      "liturg.assistant.cost.estimated_usd",
      unit: "USD",
      description: "Custo estimado acumulado em USD das inferências do Assistente.");

    _guardrailsBlockedCounter = _meter.CreateCounter<long>(
      "liturg.assistant.guardrails.blocked",
      unit: "{event}",
      description: "Quantidade de requisições barradas por guarda-corpos de segurança.");

    _anomaliesCounter = _meter.CreateCounter<long>(
      "liturg.assistant.anomalies",
      unit: "{event}",
      description: "Quantidade de alertas de consumo ou custo anômalo disparados.");
  }

  /// <summary>
  /// Registra o desfecho final de uma requisição ao Assistente.
  /// </summary>
  /// <param name="outcome">Código de desfecho (<c>completed</c>, <c>abstention</c>, <c>rejected_injection</c>, <c>rejected_quota</c>, <c>rejected_subscription</c>, <c>provider_error</c>, <c>cancelled</c>).</param>
  public void RecordRequest(string outcome) =>
    _requestsCounter.Add(1, new KeyValuePair<string, object?>("outcome", outcome));

  /// <summary>
  /// Registra a latência em milissegundos da etapa de recuperação híbrida (RAG).
  /// </summary>
  /// <param name="elapsedMs">Tempo decorrido em milissegundos.</param>
  /// <param name="hitsCount">Quantidade de trechos recuperados acima do limiar.</param>
  public void RecordRetrievalDuration(double elapsedMs, int hitsCount) =>
    _retrievalDurationMs.Record(
      Math.Max(0.0, elapsedMs),
      new KeyValuePair<string, object?>("has_hits", hitsCount > 0));

  /// <summary>
  /// Registra o tempo até o primeiro token (TTFT) em milissegundos.
  /// </summary>
  /// <param name="elapsedMs">Tempo decorrido em milissegundos.</param>
  public void RecordTtft(double elapsedMs) =>
    _ttftDurationMs.Record(Math.Max(0.0, elapsedMs));

  /// <summary>
  /// Registra a duração total do stream em milissegundos.
  /// </summary>
  /// <param name="elapsedMs">Tempo total em milissegundos.</param>
  /// <param name="outcome">Desfecho do stream.</param>
  public void RecordStreamDuration(double elapsedMs, string outcome) =>
    _streamDurationMs.Record(
      Math.Max(0.0, elapsedMs),
      new KeyValuePair<string, object?>("outcome", outcome));

  /// <summary>
  /// Registra tokens de entrada/saída e o custo estimado em USD de uma interação concluída.
  /// </summary>
  /// <param name="inputTokens">Tokens de entrada.</param>
  /// <param name="outputTokens">Tokens de saída.</param>
  /// <param name="estimatedCostUsd">Custo estimado em USD.</param>
  public void RecordTokensAndCost(int inputTokens, int outputTokens, decimal estimatedCostUsd)
  {
    if (inputTokens > 0)
    {
      _inputTokensCounter.Add(inputTokens);
    }

    if (outputTokens > 0)
    {
      _outputTokensCounter.Add(outputTokens);
    }

    if (estimatedCostUsd > 0m)
    {
      _estimatedCostUsdCounter.Add((double)estimatedCostUsd);
    }
  }

  /// <summary>
  /// Registra um bloqueio acionado por guarda-corpos de segurança.
  /// </summary>
  /// <param name="reason">Motivo canônico do bloqueio (ex.: <c>prompt_injection</c>).</param>
  public void RecordGuardrailBlocked(string reason) =>
    _guardrailsBlockedCounter.Add(1, new KeyValuePair<string, object?>("reason", reason));

  /// <summary>
  /// Registra um alerta de anomalia de consumo ou custo.
  /// </summary>
  /// <param name="kind">Tipo de anomalia conforme <c>AssistantAnomalyKinds</c>.</param>
  public void RecordAnomaly(string kind) =>
    _anomaliesCounter.Add(1, new KeyValuePair<string, object?>("kind", kind));

  /// <inheritdoc />
  public void Dispose() => _meter.Dispose();
}
