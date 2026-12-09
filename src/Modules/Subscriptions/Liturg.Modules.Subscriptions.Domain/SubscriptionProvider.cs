using Liturg.SharedKernel;

namespace Liturg.Modules.Subscriptions.Domain;

/// <summary>
/// Provedores de pagamento suportados pelo módulo de assinaturas (ADR-0034).
/// </summary>
public enum SubscriptionProvider
{
  /// <summary>
  /// Assinatura contratada via Google Play Billing (Android).
  /// </summary>
  GooglePlay = 1,

  /// <summary>
  /// Assinatura contratada via Apple App Store / StoreKit (iOS).
  /// </summary>
  AppleAppStore = 2,

  /// <summary>
  /// Assinatura contratada via Stripe (Web/PWA).
  /// </summary>
  Stripe = 3,

  /// <summary>
  /// Assinatura de cortesia ou ajuste manual concedido pelo Backoffice (ADR-0044).
  /// </summary>
  Manual = 4
}

/// <summary>
/// Converte identificadores textuais de provedor para <see cref="SubscriptionProvider"/>.
/// </summary>
public static class SubscriptionProviderParser
{
  /// <summary>
  /// Interpreta o nome ou slug de um provedor de pagamento.
  /// </summary>
  /// <param name="rawProvider">Identificador textual do provedor (ex.: <c>stripe</c>, <c>google-play</c>, <c>apple-app-store</c>, <c>manual</c>).</param>
  /// <returns>Um <see cref="Result{T}"/> com o provedor reconhecido ou erro de validação.</returns>
  public static Result<SubscriptionProvider> Parse(string? rawProvider)
  {
    if (string.IsNullOrWhiteSpace(rawProvider))
    {
      return Result.Failure<SubscriptionProvider>(SubscriptionErrors.InvalidProvider);
    }

    var normalized = rawProvider.Trim().ToLowerInvariant();
    return normalized switch
    {
      "google-play" or "googleplay" or "google_play" => Result.Success(SubscriptionProvider.GooglePlay),
      "apple-app-store" or "appleappstore" or "apple_app_store" or "apple" => Result.Success(SubscriptionProvider.AppleAppStore),
      "stripe" or "web" => Result.Success(SubscriptionProvider.Stripe),
      "manual" or "courtesy" => Result.Success(SubscriptionProvider.Manual),
      _ => Result.Failure<SubscriptionProvider>(SubscriptionErrors.InvalidProvider)
    };
  }
}
