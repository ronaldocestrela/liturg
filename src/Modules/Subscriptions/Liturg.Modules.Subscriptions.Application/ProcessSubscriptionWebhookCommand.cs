using Liturg.Modules.Subscriptions.Application.Observability;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;
using Microsoft.Extensions.Logging;

namespace Liturg.Modules.Subscriptions.Application;

/// <summary>
/// Resultado do processamento de um webhook de assinatura.
/// </summary>
/// <param name="Status">Indica se o evento foi processado ou ignorado por duplicidade.</param>
/// <param name="EventId">Identificador externo do evento recebido.</param>
/// <param name="EventKind">Classificação normalizada do evento.</param>
public sealed record WebhookProcessingResult(
  WebhookApplyStatus Status,
  string EventId,
  SubscriptionWebhookEventKind EventKind);

/// <summary>
/// Processa de forma idempotente notificações assíncronas (webhooks) dos provedores de pagamento (ADR-0034 / ADR-0050).
/// Suporta enriquecimento sob demanda fora de transação SQL, resolução de eventos fora de ordem via <see cref="IBillingCustomerRepository"/>
/// e alertas estruturados para disputas e falhas de pagamento.
/// </summary>
public sealed partial class ProcessSubscriptionWebhookCommand(
  ISubscriptionRepository repository,
  IBillingCustomerRepository billingCustomerRepository,
  ISubscriptionWebhookVerifier webhookVerifier,
  ISubscriptionReconciliationGateway reconciliationGateway,
  ISubscriptionWebhookEnricher webhookEnricher,
  IPaymentPlanCatalog planCatalog,
  TimeProvider timeProvider,
  ILogger<ProcessSubscriptionWebhookCommand> logger,
  SubscriptionsTelemetry? telemetry = null)
{
  private static readonly PlanCode DefaultPlanCode = PlanCode.Create("liturg_mensal").Value;

  /// <summary>
  /// Valida a assinatura criptográfica do webhook, enriquece metadados sob demanda quando necessário
  /// e aplica a transição de estado correspondente de forma idempotente.
  /// </summary>
  /// <param name="provider">Provedor de origem do webhook.</param>
  /// <param name="rawPayload">Corpo bruto (JSON/texto) recebido na requisição HTTP.</param>
  /// <param name="headers">Cabeçalhos HTTP relevantes para validação criptográfica.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com o resultado do processamento ou falha previsível.</returns>
  public async Task<Result<WebhookProcessingResult>> ExecuteAsync(
    SubscriptionProvider provider,
    string rawPayload,
    IReadOnlyDictionary<string, string> headers,
    CancellationToken cancellationToken = default)
  {
    if (!Enum.IsDefined(provider) || provider == SubscriptionProvider.Manual)
    {
      return Result.Failure<WebhookProcessingResult>(SubscriptionErrors.InvalidProvider);
    }

    var providerTag = provider.ToString().ToLowerInvariant();
    var parsedResult = await webhookVerifier.VerifyAndParseAsync(
      provider,
      rawPayload,
      headers,
      cancellationToken);

    if (parsedResult.IsFailure)
    {
      if (string.Equals(parsedResult.Error.Code, SubscriptionErrors.InvalidWebhookSignature.Code, StringComparison.Ordinal))
      {
        LogInvalidWebhookSignature(logger, provider);
        telemetry?.RecordWebhookReceived(providerTag, "unknown", "invalid_signature");
      }
      else
      {
        telemetry?.RecordWebhookReceived(providerTag, "unknown", "failed");
      }

      return Result.Failure<WebhookProcessingResult>(parsedResult.Error);
    }

    var notification = parsedResult.Value;

    // Short-circuit leve antes de qualquer chamada externa de enriquecimento ou abertura de transação SQL.
    if (await repository.HasProcessedWebhookEventAsync(notification.Provider, notification.ExternalEventId, cancellationToken))
    {
      telemetry?.RecordWebhookReceived(providerTag, notification.RawEventType, "duplicate");
      return Result.Success(new WebhookProcessingResult(
        WebhookApplyStatus.Duplicate,
        notification.ExternalEventId,
        notification.Kind));
    }

    var utcNow = timeProvider.GetUtcNow();

    if (notification.Kind == SubscriptionWebhookEventKind.Ignored)
    {
      var ignoredResult = await repository.ApplyWebhookUpdateAsync(
        notification.Provider,
        notification.ExternalEventId,
        notification.RawEventType,
        utcNow,
        _ => Task.FromResult(Result.Success<Subscription?>(null)),
        cancellationToken,
        notification.UserId);

      if (ignoredResult.IsSuccess)
      {
        var ignoredStatus = ignoredResult.Value == WebhookApplyStatus.Duplicate ? "duplicate" : "ignored";
        telemetry?.RecordWebhookReceived(providerTag, notification.RawEventType, ignoredStatus);
        return Result.Success(new WebhookProcessingResult(ignoredResult.Value, notification.ExternalEventId, notification.Kind));
      }

      telemetry?.RecordWebhookReceived(providerTag, notification.RawEventType, "failed");
      return Result.Failure<WebhookProcessingResult>(ignoredResult.Error);
    }

    var enrichedResult = await EnrichNotificationAsync(notification, utcNow, cancellationToken);
    if (enrichedResult.IsFailure)
    {
      telemetry?.RecordWebhookReceived(providerTag, notification.RawEventType, "enrichment_failed");
      return Result.Failure<WebhookProcessingResult>(enrichedResult.Error);
    }

    var resolved = enrichedResult.Value;
    EmitOperationalAlerts(resolved);

    var applyResult = await repository.ApplyWebhookUpdateAsync(
      resolved.Provider,
      resolved.ExternalEventId,
      resolved.RawEventType,
      utcNow,
      ct => ResolveSubscriptionMutationAsync(resolved, utcNow, ct),
      cancellationToken,
      resolved.UserId);

    if (applyResult.IsFailure)
    {
      telemetry?.RecordWebhookReceived(providerTag, resolved.RawEventType, "failed");
      return Result.Failure<WebhookProcessingResult>(applyResult.Error);
    }

    var appliedTag = applyResult.Value == WebhookApplyStatus.Duplicate ? "duplicate" : "processed";
    telemetry?.RecordWebhookReceived(providerTag, resolved.RawEventType, appliedTag);

    return Result.Success(new WebhookProcessingResult(
      applyResult.Value,
      resolved.ExternalEventId,
      resolved.Kind));
  }

  private async Task<Result<SubscriptionWebhookNotification>> EnrichNotificationAsync(
    SubscriptionWebhookNotification notification,
    DateTimeOffset utcNow,
    CancellationToken cancellationToken)
  {
    var externalSubId = notification.ExternalSubscriptionId;
    var externalCustomerId = notification.ExternalCustomerId;
    var userId = notification.UserId;
    var planCode = notification.PlanCode;
    var periodEndUtc = notification.CurrentPeriodEndUtc;

    // Prioriza o mapeamento canônico de price_... no catálogo para refletir trocas de plano no Customer Portal.
    if (!string.IsNullOrWhiteSpace(notification.ProviderPriceId))
    {
      var catalogPlan = planCatalog.ResolvePlanCodeByPriceId(notification.Provider, notification.ProviderPriceId);
      if (catalogPlan.HasValue)
      {
        planCode = catalogPlan.Value;
      }
    }

    // checkout.session.completed normalmente não traz current_period_end no payload bruto; consulta a assinatura server-side.
    if (string.Equals(notification.RawEventType, "checkout.session.completed", StringComparison.Ordinal)
        && notification.Kind == SubscriptionWebhookEventKind.ActivatedOrRenewed
        && externalSubId.HasValue
        && (periodEndUtc is null || planCode is null))
    {
      var snapshotResult = await reconciliationGateway.FetchSubscriptionAsync(
        notification.Provider,
        externalSubId.Value,
        cancellationToken);

      if (snapshotResult.IsFailure)
      {
        return Result.Failure<SubscriptionWebhookNotification>(SubscriptionErrors.WebhookEnrichmentFailed);
      }

      var snapshot = snapshotResult.Value;
      periodEndUtc ??= snapshot.CurrentPeriodEndUtc;
      planCode ??= snapshot.PlanCode;
      externalCustomerId ??= snapshot.ExternalCustomerId;
      userId ??= snapshot.UserId;
    }

    // charge.refunded e charge.dispute.created não carregam subscription diretamente; resolve via fatura/cobrança.
    if (notification.RawEventType is "charge.refunded" or "charge.dispute.created"
        && externalSubId is null
        && (!string.IsNullOrWhiteSpace(notification.ExternalInvoiceId) || !string.IsNullOrWhiteSpace(notification.ExternalChargeId)))
    {
      var chargeContextResult = await webhookEnricher.ResolveChargeContextAsync(
        notification.Provider,
        notification.ExternalInvoiceId,
        notification.ExternalChargeId,
        cancellationToken);

      if (chargeContextResult.IsSuccess)
      {
        externalSubId ??= chargeContextResult.Value.ExternalSubscriptionId;
        externalCustomerId ??= chargeContextResult.Value.ExternalCustomerId;
      }
      else if (externalCustomerId is null && userId is null)
      {
        // Sem customerId nem userId para fallback local, retorna erro transitório para retentativa da Stripe.
        return Result.Failure<SubscriptionWebhookNotification>(SubscriptionErrors.WebhookEnrichmentFailed);
      }
    }

    // Resolve UserId via BillingCustomers quando o evento chegou sem metadata.user_id (ex.: fora de ordem).
    if (userId is null && externalCustomerId.HasValue)
    {
      var billingCustomer = await billingCustomerRepository.GetByExternalCustomerIdAsync(
        notification.Provider,
        externalCustomerId.Value,
        cancellationToken);

      userId = billingCustomer?.UserId;
    }

    // Garante persistência do vínculo BillingCustomer (ex.: checkout.session.completed antes do retorno à success_url).
    if (userId.HasValue && externalCustomerId.HasValue)
    {
      await EnsureBillingCustomerLinkedAsync(
        userId.Value,
        notification.Provider,
        externalCustomerId.Value,
        utcNow,
        cancellationToken);
    }

    return Result.Success(notification with
    {
      ExternalSubscriptionId = externalSubId,
      ExternalCustomerId = externalCustomerId,
      UserId = userId,
      PlanCode = planCode,
      CurrentPeriodEndUtc = periodEndUtc
    });
  }

  private async Task EnsureBillingCustomerLinkedAsync(
    Guid userId,
    SubscriptionProvider provider,
    ExternalCustomerId externalCustomerId,
    DateTimeOffset utcNow,
    CancellationToken cancellationToken)
  {
    var existing = await billingCustomerRepository.GetByUserAsync(userId, provider, cancellationToken);
    if (existing is not null)
    {
      return;
    }

    var created = BillingCustomer.Create(userId, provider, externalCustomerId, utcNow);
    if (created.IsSuccess)
    {
      // Conflitos concorrentes (ex.: retorno síncrono + webhook simultâneos) não impedem a ativação da assinatura.
      await billingCustomerRepository.UpsertAsync(created.Value, cancellationToken);
    }
  }

  private async Task<Result<Subscription?>> ResolveSubscriptionMutationAsync(
    SubscriptionWebhookNotification notification,
    DateTimeOffset utcNow,
    CancellationToken cancellationToken)
  {
    Subscription? existing = null;
    if (notification.ExternalSubscriptionId.HasValue)
    {
      existing = await repository.GetByExternalIdAsync(
        notification.Provider,
        notification.ExternalSubscriptionId.Value,
        cancellationToken);
    }
    else if (notification.Kind == SubscriptionWebhookEventKind.Revoked && notification.UserId.HasValue)
    {
      // Fallback para charge.refunded / charge.dispute.created quando apenas o cliente foi resolvido via BillingCustomers.
      var latest = await repository.GetLatestByUserIdAsync(notification.UserId.Value, cancellationToken);
      if (latest is not null && latest.Provider == notification.Provider)
      {
        existing = latest;
      }
    }

    if (existing is null)
    {
      // Permite criar a assinatura via webhook (checkout.session.completed ou evento fora de ordem) quando há UserId, ExternalSubscriptionId e período.
      if (notification.Kind == SubscriptionWebhookEventKind.ActivatedOrRenewed
          && notification.UserId is { } userId
          && notification.ExternalSubscriptionId is { } extSubId
          && notification.CurrentPeriodEndUtc is { } periodEnd)
      {
        var periodResult = SubscriptionPeriod.Create(periodEnd);
        if (periodResult.IsFailure)
        {
          return Result.Failure<Subscription?>(periodResult.Error);
        }

        var created = Subscription.Create(
          userId,
          notification.PlanCode ?? DefaultPlanCode,
          SubscriptionStatus.Active,
          notification.Provider,
          extSubId,
          periodResult.Value,
          utcNow);

        return created.IsSuccess
          ? Result.Success<Subscription?>(created.Value)
          : Result.Failure<Subscription?>(created.Error);
      }

      // Evento para assinatura ainda desconhecida sem metadados de criação é registrado sem erro para evitar loops de retry no provedor.
      return Result.Success<Subscription?>(null);
    }

    Result transitionResult = notification.Kind switch
    {
      SubscriptionWebhookEventKind.ActivatedOrRenewed => ApplyRenew(existing, notification, utcNow),
      SubscriptionWebhookEventKind.EnteredGracePeriod => ApplyGracePeriod(existing, notification, utcNow),
      SubscriptionWebhookEventKind.Canceled => ApplyCancel(existing, notification, utcNow),
      SubscriptionWebhookEventKind.Expired => existing.Expire(utcNow),
      SubscriptionWebhookEventKind.Revoked => existing.Revoke(utcNow),
      _ => Result.Success()
    };

    if (transitionResult.IsFailure)
    {
      // Eventos atrasados/fora de ordem após Revoked ou Expired não devem gerar 422 nem retentativas infinitas na Stripe.
      if (string.Equals(transitionResult.Error.Code, SubscriptionErrors.InvalidStateTransition.Code, StringComparison.Ordinal))
      {
        LogStaleTransitionIgnored(
          logger,
          notification.ExternalEventId,
          notification.RawEventType,
          existing.Status,
          notification.Kind);
        return Result.Success<Subscription?>(null);
      }

      return Result.Failure<Subscription?>(transitionResult.Error);
    }

    return Result.Success<Subscription?>(existing);
  }

  private void EmitOperationalAlerts(SubscriptionWebhookNotification notification)
  {
    if (string.Equals(notification.RawEventType, "charge.dispute.created", StringComparison.Ordinal))
    {
      LogChargeDisputeAlert(
        logger,
        notification.ExternalEventId,
        notification.ExternalSubscriptionId?.Value ?? "desconhecida",
        notification.UserId);
    }
    else if (string.Equals(notification.RawEventType, "invoice.payment_failed", StringComparison.Ordinal))
    {
      LogInvoicePaymentFailed(
        logger,
        notification.ExternalEventId,
        notification.ExternalSubscriptionId?.Value ?? "desconhecida",
        notification.UserId);
    }
  }

  private static Result ApplyRenew(
    Subscription subscription,
    SubscriptionWebhookNotification notification,
    DateTimeOffset utcNow)
  {
    var periodEnd = notification.CurrentPeriodEndUtc ?? subscription.CurrentPeriodEndUtc;
    var periodResult = SubscriptionPeriod.Create(periodEnd);
    return periodResult.IsFailure
      ? Result.Failure(periodResult.Error)
      : subscription.Renew(periodResult.Value, notification.PlanCode, utcNow);
  }

  private static Result ApplyGracePeriod(
    Subscription subscription,
    SubscriptionWebhookNotification notification,
    DateTimeOffset utcNow)
  {
    // Preserva o maior prazo entre o período já pago e a janela de retentativa (next_payment_attempt) para nunca encurtar acesso pago.
    var periodEnd = notification.CurrentPeriodEndUtc is { } candidate && candidate > subscription.CurrentPeriodEndUtc
      ? candidate
      : subscription.CurrentPeriodEndUtc;
    var periodResult = SubscriptionPeriod.Create(periodEnd);
    return periodResult.IsFailure
      ? Result.Failure(periodResult.Error)
      : subscription.EnterGracePeriod(periodResult.Value, utcNow);
  }

  private static Result ApplyCancel(
    Subscription subscription,
    SubscriptionWebhookNotification notification,
    DateTimeOffset utcNow)
  {
    var periodEnd = notification.CurrentPeriodEndUtc ?? subscription.CurrentPeriodEndUtc;
    var periodResult = SubscriptionPeriod.Create(periodEnd);
    return periodResult.IsFailure
      ? Result.Failure(periodResult.Error)
      : subscription.Cancel(periodResult.Value, utcNow);
  }

  [LoggerMessage(
    Level = LogLevel.Warning,
    Message = "Assinatura criptográfica inválida recebida no webhook do provedor {Provider}.")]
  private static partial void LogInvalidWebhookSignature(ILogger logger, SubscriptionProvider provider);

  [LoggerMessage(
    Level = LogLevel.Warning,
    Message = "ALERTA ANTI-CHARGEBACK: disputa recebida (evento {EventId}, assinatura {ExternalSubscriptionId}, usuário {UserId}). Revogação imediata aplicada.")]
  private static partial void LogChargeDisputeAlert(
    ILogger logger,
    string eventId,
    string externalSubscriptionId,
    Guid? userId);

  [LoggerMessage(
    Level = LogLevel.Warning,
    Message = "Falha de pagamento recebida em webhook (evento {EventId}, assinatura {ExternalSubscriptionId}, usuário {UserId}). Assinatura movida para GracePeriod.")]
  private static partial void LogInvoicePaymentFailed(
    ILogger logger,
    string eventId,
    string externalSubscriptionId,
    Guid? userId);

  [LoggerMessage(
    Level = LogLevel.Warning,
    Message = "Transição obsoleta ignorada no webhook {EventId} ({EventType}): estado atual {CurrentStatus}, evento {EventKind}.")]
  private static partial void LogStaleTransitionIgnored(
    ILogger logger,
    string eventId,
    string eventType,
    SubscriptionStatus currentStatus,
    SubscriptionWebhookEventKind eventKind);
}
