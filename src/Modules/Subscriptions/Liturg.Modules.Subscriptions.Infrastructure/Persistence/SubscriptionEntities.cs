namespace Liturg.Modules.Subscriptions.Infrastructure.Persistence;

/// <summary>
/// Registro persistido de assinatura no schema <c>subscriptions</c> do SQL Server.
/// </summary>
public sealed class SubscriptionEntity
{
  /// <summary>
  /// Identificador único da assinatura.
  /// </summary>
  public Guid Id { get; set; }

  /// <summary>
  /// Identificador da conta LITURG proprietária.
  /// </summary>
  public Guid UserId { get; set; }

  /// <summary>
  /// Código do plano contratado.
  /// </summary>
  public string PlanCode { get; set; } = string.Empty;

  /// <summary>
  /// Estado atual armazenado como inteiro do enum <c>SubscriptionStatus</c>.
  /// </summary>
  public int Status { get; set; }

  /// <summary>
  /// Provedor de pagamento armazenado como inteiro do enum <c>SubscriptionProvider</c>.
  /// </summary>
  public int Provider { get; set; }

  /// <summary>
  /// Identificador da assinatura no provedor externo.
  /// </summary>
  public string ExternalSubscriptionId { get; set; } = string.Empty;

  /// <summary>
  /// Data e hora em UTC de encerramento do ciclo pago atual.
  /// </summary>
  public DateTimeOffset CurrentPeriodEndUtc { get; set; }

  /// <summary>
  /// Data e hora em UTC de criação do registro.
  /// </summary>
  public DateTimeOffset CreatedAtUtc { get; set; }

  /// <summary>
  /// Data e hora em UTC da última atualização.
  /// </summary>
  public DateTimeOffset UpdatedAtUtc { get; set; }
}

/// <summary>
/// Registro de evento de webhook já processado para garantir idempotência no banco de dados.
/// </summary>
public sealed class ProcessedWebhookEventEntity
{
  /// <summary>
  /// Provedor de origem armazenado como inteiro do enum <c>SubscriptionProvider</c>.
  /// </summary>
  public int Provider { get; set; }

  /// <summary>
  /// Identificador único do evento no provedor externo.
  /// </summary>
  public string ExternalEventId { get; set; } = string.Empty;

  /// <summary>
  /// Nome original do evento recebido para auditoria.
  /// </summary>
  public string EventType { get; set; } = string.Empty;

  /// <summary>
  /// Data e hora em UTC em que o evento foi processado.
  /// </summary>
  public DateTimeOffset ProcessedAtUtc { get; set; }

  /// <summary>
  /// Identificador opcional da conta LITURG associada ao webhook para trilha administrativa (ADR-0044).
  /// </summary>
  public Guid? UserId { get; set; }
}

/// <summary>
/// Registro persistido de cliente de cobrança no schema <c>subscriptions</c> do SQL Server (ADR-0049).
/// </summary>
public sealed class BillingCustomerEntity
{
  /// <summary>
  /// Identificador único do vínculo de cliente de cobrança.
  /// </summary>
  public Guid Id { get; set; }

  /// <summary>
  /// Identificador da conta LITURG proprietária.
  /// </summary>
  public Guid UserId { get; set; }

  /// <summary>
  /// Provedor de pagamento armazenado como inteiro do enum <c>SubscriptionProvider</c>.
  /// </summary>
  public int Provider { get; set; }

  /// <summary>
  /// Identificador do cliente no provedor externo (ex.: <c>cus_...</c> na Stripe).
  /// </summary>
  public string ExternalCustomerId { get; set; } = string.Empty;

  /// <summary>
  /// Data e hora em UTC de criação do registro.
  /// </summary>
  public DateTimeOffset CreatedAtUtc { get; set; }

  /// <summary>
  /// Data e hora em UTC da última atualização do registro.
  /// </summary>
  public DateTimeOffset UpdatedAtUtc { get; set; }
}
