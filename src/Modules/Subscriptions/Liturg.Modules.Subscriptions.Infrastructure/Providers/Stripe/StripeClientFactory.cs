using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;
using Microsoft.Extensions.Options;
using Stripe;

namespace Liturg.Modules.Subscriptions.Infrastructure.Providers.Stripe;

/// <summary>
/// Fábrica encapsulada de <see cref="IStripeClient"/> para o módulo Subscriptions (ADR-0050).
/// Mantém os tipos do SDK <c>Stripe.net</c> isolados exclusivamente na camada Infrastructure.
/// </summary>
public sealed class StripeClientFactory(
  IHttpClientFactory httpClientFactory,
  IOptionsMonitor<SubscriptionsOptions> optionsMonitor)
{
  /// <summary>
  /// Versão da API Stripe fixada para a integração do LITURG (ADR-0050).
  /// </summary>
  public const string PinnedApiVersion = "2026-06-24.dahlia";

  /// <summary>
  /// Número padrão de retentativas seguras de rede aplicadas ao cliente Stripe.
  /// </summary>
  public const int DefaultMaxNetworkRetries = 2;

  /// <summary>
  /// Cria uma instância configurada de <see cref="IStripeClient"/> usando a chave ativa (preferencialmente RAK <c>rk_...</c>).
  /// </summary>
  /// <returns>
  /// <see cref="Result{T}"/> com o cliente pronto para uso ou falha <see cref="SubscriptionErrors.ProviderUnavailable"/>
  /// quando o provedor Stripe estiver desabilitado ou sem credencial configurada.
  /// </returns>
  public Result<IStripeClient> CreateClient()
  {
    var stripe = optionsMonitor.CurrentValue.Stripe;
    var apiKey = stripe.ResolveApiKey();

    if (!stripe.Enabled || string.IsNullOrWhiteSpace(apiKey))
    {
      return Result.Failure<IStripeClient>(SubscriptionErrors.ProviderUnavailable);
    }

    var httpClient = httpClientFactory.CreateClient(ConfiguredSubscriptionReceiptVerifier.ProvidersHttpClientName);
    var systemNetHttpClient = new SystemNetHttpClient(
      httpClient,
      maxNetworkRetries: DefaultMaxNetworkRetries);

    var client = new StripeClient(
      apiKey: apiKey,
      httpClient: systemNetHttpClient,
      apiBase: stripe.ApiBaseUrl.TrimEnd('/'));

    return Result.Success<IStripeClient>(client);
  }

  /// <summary>
  /// Cria <see cref="RequestOptions"/> com <c>Idempotency-Key</c> determinística para chamadas mutáveis à Stripe.
  /// </summary>
  /// <param name="idempotencyKey">Chave de idempotência não vazia (ex.: <c>checkout:{userId}:{planCode}:{window}</c>).</param>
  /// <returns><see cref="Result{T}"/> contendo as opções de requisição ou erro de validação.</returns>
  public Result<RequestOptions> CreateIdempotentRequestOptions(string idempotencyKey)
  {
    if (string.IsNullOrWhiteSpace(idempotencyKey))
    {
      return Result.Failure<RequestOptions>(new Error(
        "subscriptions.stripe_idempotency_key_invalid",
        "A chave de idempotência para chamadas mutáveis à Stripe é obrigatória.",
        ErrorType.Validation));
    }

    var normalized = idempotencyKey.Trim();
    if (normalized.Length > 255)
    {
      normalized = normalized[..255];
    }

    return Result.Success(new RequestOptions
    {
      IdempotencyKey = normalized
    });
  }
}
