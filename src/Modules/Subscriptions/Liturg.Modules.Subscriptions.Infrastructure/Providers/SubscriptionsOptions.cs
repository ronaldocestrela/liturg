namespace Liturg.Modules.Subscriptions.Infrastructure.Providers;

/// <summary>
/// Opções raiz de configuração dos provedores de pagamento do módulo Subscriptions (ADR-0030 / ADR-0034).
/// </summary>
public sealed class SubscriptionsOptions
{
  /// <summary>
  /// Nome da seção de configuração no <c>IConfiguration</c>.
  /// </summary>
  public const string SectionName = "Subscriptions";

  /// <summary>
  /// Configurações do provedor Stripe (Web/PWA).
  /// </summary>
  public StripeSubscriptionOptions Stripe { get; set; } = new();

  /// <summary>
  /// Configurações do provedor Google Play Billing (Android).
  /// </summary>
  public GooglePlaySubscriptionOptions GooglePlay { get; set; } = new();

  /// <summary>
  /// Configurações do provedor Apple App Store / StoreKit (iOS).
  /// </summary>
  public AppleAppStoreSubscriptionOptions AppleAppStore { get; set; } = new();
}

/// <summary>
/// Configurações de integração com o Stripe para assinaturas Web/PWA.
/// </summary>
public sealed class StripeSubscriptionOptions
{
  /// <summary>
  /// Habilita o provedor Stripe no servidor.
  /// </summary>
  public bool Enabled { get; set; }

  /// <summary>
  /// Chave secreta da API do Stripe (<c>sk_...</c>) usada na verificação de sessões/assinaturas.
  /// </summary>
  public string SecretKey { get; set; } = string.Empty;

  /// <summary>
  /// Segredo de assinatura HMAC dos webhooks do Stripe (<c>whsec_...</c>).
  /// </summary>
  public string WebhookSecret { get; set; } = string.Empty;

  /// <summary>
  /// Tolerância máxima de idade (em segundos) do timestamp presente no cabeçalho <c>Stripe-Signature</c>.
  /// </summary>
  public int WebhookToleranceSeconds { get; set; } = 300;

  /// <summary>
  /// URL base da API do Stripe (sobrescrevível em testes).
  /// </summary>
  public string ApiBaseUrl { get; set; } = "https://api.stripe.com";
}

/// <summary>
/// Configurações de integração com o Google Play Billing (Android).
/// </summary>
public sealed class GooglePlaySubscriptionOptions
{
  /// <summary>
  /// Habilita o provedor Google Play no servidor.
  /// </summary>
  public bool Enabled { get; set; }

  /// <summary>
  /// Nome do pacote Android cadastrado no Google Play Console (ex.: <c>br.com.liturg.app</c>).
  /// </summary>
  public string PackageName { get; set; } = string.Empty;

  /// <summary>
  /// Token de acesso OAuth2 ou credencial de verificação da Google Play Developer API.
  /// </summary>
  public string AccessToken { get; set; } = string.Empty;

  /// <summary>
  /// Segredo compartilhado (HMAC/token) para autenticar notificações push Pub/Sub recebidas no webhook.
  /// </summary>
  public string WebhookSecret { get; set; } = string.Empty;
}

/// <summary>
/// Configurações de integração com a Apple App Store / StoreKit (iOS).
/// </summary>
public sealed class AppleAppStoreSubscriptionOptions
{
  /// <summary>
  /// Habilita o provedor Apple App Store no servidor.
  /// </summary>
  public bool Enabled { get; set; }

  /// <summary>
  /// Bundle ID do aplicativo iOS na App Store Connect.
  /// </summary>
  public string BundleId { get; set; } = string.Empty;

  /// <summary>
  /// Token Bearer (JWT assinado) para consultas à App Store Server API.
  /// </summary>
  public string ApiBearerToken { get; set; } = string.Empty;

  /// <summary>
  /// Segredo compartilhado para validação de autenticidade de notificações encaminhadas ao webhook.
  /// </summary>
  public string WebhookSecret { get; set; } = string.Empty;
}
