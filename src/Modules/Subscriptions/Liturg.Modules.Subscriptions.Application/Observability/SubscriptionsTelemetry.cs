using System.Diagnostics.Metrics;

namespace Liturg.Modules.Subscriptions.Application.Observability;

/// <summary>
/// Instrumentação de métricas nativas do módulo Subscriptions via <see cref="Meter"/> (ADR-0051).
/// Compatível com OpenTelemetry, Prometheus, Azure Monitor e <c>dotnet-counters</c>.
/// </summary>
public sealed class SubscriptionsTelemetry : IDisposable
{
  /// <summary>
  /// Nome canônico do <see cref="Meter"/> exposto pelo módulo Subscriptions.
  /// </summary>
  public const string MeterName = "Liturg.Subscriptions";

  private readonly Meter _meter;
  private readonly Counter<long> _checkoutCreatedCounter;
  private readonly Counter<long> _checkoutVerifiedCounter;
  private readonly Counter<long> _webhookReceivedCounter;
  private readonly Counter<long> _portalCreatedCounter;
  private readonly Counter<long> _reconciledCounter;

  /// <summary>
  /// Inicializa os instrumentos de métricas do módulo Subscriptions.
  /// </summary>
  public SubscriptionsTelemetry()
  {
    _meter = new Meter(MeterName, "1.0.0");

    _checkoutCreatedCounter = _meter.CreateCounter<long>(
      "liturg.subscriptions.checkout.created",
      unit: "{session}",
      description: "Total de sessões de checkout recorrente criadas por provedor e plano.");

    _checkoutVerifiedCounter = _meter.CreateCounter<long>(
      "liturg.subscriptions.checkout.verified",
      unit: "{verification}",
      description: "Total de verificações síncronas de recibo/checkout por provedor e desfecho.");

    _webhookReceivedCounter = _meter.CreateCounter<long>(
      "liturg.subscriptions.webhook.received",
      unit: "{event}",
      description: "Total de eventos de webhook recebidos por provedor, tipo e status de aplicação.");

    _portalCreatedCounter = _meter.CreateCounter<long>(
      "liturg.subscriptions.portal.created",
      unit: "{session}",
      description: "Total de sessões do portal de autogestão (Customer Portal) criadas por provedor.");

    _reconciledCounter = _meter.CreateCounter<long>(
      "liturg.subscriptions.reconciled",
      unit: "{reconciliation}",
      description: "Total de reconciliações administrativas de assinatura por provedor e desfecho.");
  }

  /// <summary>
  /// Registra a criação bem-sucedida de uma sessão de checkout recorrente.
  /// </summary>
  /// <param name="provider">Identificador canônico do provedor (ex.: <c>stripe</c>).</param>
  /// <param name="planCode">Código interno do plano selecionado (ex.: <c>liturg_mensal</c>).</param>
  public void RecordCheckoutCreated(string provider, string planCode) =>
    _checkoutCreatedCounter.Add(
      1,
      new KeyValuePair<string, object?>("provider", provider),
      new KeyValuePair<string, object?>("plan_code", planCode));

  /// <summary>
  /// Registra o desfecho de uma verificação síncrona de recibo ou sessão de checkout.
  /// </summary>
  /// <param name="provider">Identificador canônico do provedor (ex.: <c>stripe</c>).</param>
  /// <param name="outcome">Código de desfecho (<c>success</c>, <c>ownership_mismatch</c>, <c>payment_not_completed</c>, <c>provider_error</c>, <c>validation_error</c>).</param>
  public void RecordCheckoutVerified(string provider, string outcome) =>
    _checkoutVerifiedCounter.Add(
      1,
      new KeyValuePair<string, object?>("provider", provider),
      new KeyValuePair<string, object?>("outcome", outcome));

  /// <summary>
  /// Registra o recebimento e resultado do processamento de um evento de webhook.
  /// </summary>
  /// <param name="provider">Identificador canônico do provedor (ex.: <c>stripe</c>).</param>
  /// <param name="eventType">Tipo bruto do evento (ex.: <c>invoice.paid</c>, <c>checkout.session.completed</c>).</param>
  /// <param name="applyStatus">Status de aplicação (<c>processed</c>, <c>duplicate</c>, <c>ignored</c>, <c>invalid_signature</c>, <c>enrichment_failed</c>, <c>failed</c>).</param>
  public void RecordWebhookReceived(string provider, string eventType, string applyStatus) =>
    _webhookReceivedCounter.Add(
      1,
      new KeyValuePair<string, object?>("provider", provider),
      new KeyValuePair<string, object?>("event_type", eventType),
      new KeyValuePair<string, object?>("apply_status", applyStatus));

  /// <summary>
  /// Registra a criação bem-sucedida de uma sessão no portal de autogestão do assinante.
  /// </summary>
  /// <param name="provider">Identificador canônico do provedor (ex.: <c>stripe</c>).</param>
  public void RecordPortalCreated(string provider) =>
    _portalCreatedCounter.Add(
      1,
      new KeyValuePair<string, object?>("provider", provider));

  /// <summary>
  /// Registra o desfecho de uma reconciliação administrativa disparada pelo Backoffice.
  /// </summary>
  /// <param name="provider">Identificador canônico do provedor (ex.: <c>stripe</c> ou <c>none</c>).</param>
  /// <param name="outcome">Código de desfecho (<c>success</c>, <c>not_found</c>, <c>unsupported_provider</c>, <c>provider_error</c>).</param>
  public void RecordReconciled(string provider, string outcome) =>
    _reconciledCounter.Add(
      1,
      new KeyValuePair<string, object?>("provider", provider),
      new KeyValuePair<string, object?>("outcome", outcome));

  /// <inheritdoc />
  public void Dispose() => _meter.Dispose();
}
