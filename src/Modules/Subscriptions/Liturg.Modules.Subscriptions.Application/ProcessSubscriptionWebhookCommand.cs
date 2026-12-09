using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;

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
/// Processa de forma idempotente notificações assíncronas (webhooks) dos provedores de pagamento (ADR-0034).
/// </summary>
public sealed class ProcessSubscriptionWebhookCommand(
  ISubscriptionRepository repository,
  ISubscriptionWebhookVerifier webhookVerifier,
  TimeProvider timeProvider)
{
  /// <summary>
  /// Valida a assinatura criptográfica do webhook e aplica a transição de estado correspondente.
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

    var parsedResult = await webhookVerifier.VerifyAndParseAsync(
      provider,
      rawPayload,
      headers,
      cancellationToken);

    if (parsedResult.IsFailure)
    {
      return Result.Failure<WebhookProcessingResult>(parsedResult.Error);
    }

    var notification = parsedResult.Value;
    var utcNow = timeProvider.GetUtcNow();

    var applyResult = await repository.ApplyWebhookUpdateAsync(
      notification.Provider,
      notification.ExternalEventId,
      notification.RawEventType,
      utcNow,
      ct => ResolveSubscriptionMutationAsync(notification, utcNow, ct),
      cancellationToken,
      notification.UserId);

    if (applyResult.IsFailure)
    {
      return Result.Failure<WebhookProcessingResult>(applyResult.Error);
    }

    return Result.Success(new WebhookProcessingResult(
      applyResult.Value,
      notification.ExternalEventId,
      notification.Kind));
  }

  private async Task<Result<Subscription?>> ResolveSubscriptionMutationAsync(
    SubscriptionWebhookNotification notification,
    DateTimeOffset utcNow,
    CancellationToken cancellationToken)
  {
    if (notification.Kind == SubscriptionWebhookEventKind.Ignored || notification.ExternalSubscriptionId is null)
    {
      return Result.Success<Subscription?>(null);
    }

    var existing = await repository.GetByExternalIdAsync(
      notification.Provider,
      notification.ExternalSubscriptionId.Value,
      cancellationToken);

    if (existing is null)
    {
      // Permite criar a assinatura via webhook quando o evento inicial já traz UserId, PlanCode e CurrentPeriodEndUtc.
      if (notification.Kind == SubscriptionWebhookEventKind.ActivatedOrRenewed
          && notification.UserId is { } userId
          && notification.PlanCode is { } planCode
          && notification.CurrentPeriodEndUtc is { } periodEnd)
      {
        var periodResult = SubscriptionPeriod.Create(periodEnd);
        if (periodResult.IsFailure)
        {
          return Result.Failure<Subscription?>(periodResult.Error);
        }

        var created = Subscription.Create(
          userId,
          planCode,
          SubscriptionStatus.Active,
          notification.Provider,
          notification.ExternalSubscriptionId.Value,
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
      return Result.Failure<Subscription?>(transitionResult.Error);
    }

    return Result.Success<Subscription?>(existing);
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
    var periodEnd = notification.CurrentPeriodEndUtc ?? subscription.CurrentPeriodEndUtc;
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
}
