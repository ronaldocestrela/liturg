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
  /// URL pública base da aplicação Web/PWA utilizada para compor <c>success_url</c>, <c>cancel_url</c> e <c>return_url</c> (ex.: <c>https://liturg.app</c>).
  /// </summary>
  public string WebPublicUrl { get; set; } = string.Empty;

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
/// Configurações de integração com o Stripe para assinaturas Web/PWA (ADR-0034 / ADR-0049 / ADR-0050).
/// </summary>
public sealed class StripeSubscriptionOptions
{
  /// <summary>
  /// Habilita o provedor Stripe no servidor.
  /// </summary>
  public bool Enabled { get; set; }

  /// <summary>
  /// Chave de API restrita da Stripe (RAK, prefixo <c>rk_test_...</c> ou <c>rk_live_...</c>) recomendada como padrão.
  /// </summary>
  public string ApiKey { get; set; } = string.Empty;

  /// <summary>
  /// Chave secreta legada da API do Stripe (<c>sk_...</c>), mantida apenas como fallback retrocompatível
  /// quando <see cref="ApiKey"/> não estiver preenchida.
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

  /// <summary>
  /// Versão da API Stripe fixada nas requisições HTTP diretas (ADR-0050).
  /// </summary>
  public string ApiVersion { get; set; } = "2026-06-24.dahlia";

  /// <summary>
  /// Identificador do objeto Price mensal na Stripe (<c>price_...</c>).
  /// </summary>
  public string PriceMonthly { get; set; } = string.Empty;

  /// <summary>
  /// Identificador do objeto Price anual na Stripe (<c>price_...</c>).
  /// </summary>
  public string PriceAnnual { get; set; } = string.Empty;

  /// <summary>
  /// Quantidade opcional de dias de degustação (<c>trial_period_days</c>) aplicada no checkout quando elegível.
  /// </summary>
  public int TrialDays { get; set; }

  /// <summary>
  /// Indica se códigos promocionais/cupons são aceitos no Stripe Checkout.
  /// </summary>
  public bool AllowPromotionCodes { get; set; } = true;

  /// <summary>
  /// Habilita o cálculo automático de impostos (<c>automatic_tax</c>) no Stripe Checkout.
  /// </summary>
  public bool TaxEnabled { get; set; }

  /// <summary>
  /// Identificador opcional da configuração do Stripe Customer Portal (<c>bpc_...</c>).
  /// </summary>
  public string PortalConfigurationId { get; set; } = string.Empty;

  /// <summary>
  /// Catálogo estático de planos configurados no servidor com metadados de exibição e vínculo a <c>PriceId</c> (ADR-0049).
  /// </summary>
  public List<StripePlanCatalogItemOptions> Plans { get; set; } = [];

  /// <summary>
  /// Resolve a credencial ativa de chamada à API Stripe, priorizando <see cref="ApiKey"/> (<c>rk_...</c>)
  /// sobre o fallback legado <see cref="SecretKey"/> (<c>sk_...</c>).
  /// </summary>
  /// <returns>Chave normalizada ou cadeia vazia se nenhuma credencial estiver configurada.</returns>
  public string ResolveApiKey()
  {
    if (!string.IsNullOrWhiteSpace(ApiKey))
    {
      return ApiKey.Trim();
    }

    return string.IsNullOrWhiteSpace(SecretKey) ? string.Empty : SecretKey.Trim();
  }

  /// <summary>
  /// Resolve o identificador <c>PriceId</c> da Stripe para um item do catálogo, utilizando o valor explícito do item
  /// ou fazendo fallback para <see cref="PriceMonthly"/> / <see cref="PriceAnnual"/> conforme <see cref="StripePlanCatalogItemOptions.BillingInterval"/>.
  /// </summary>
  /// <param name="plan">Item do catálogo de planos.</param>
  /// <returns>Identificador <c>price_...</c> resolvido ou cadeia vazia.</returns>
  public string ResolvePlanPriceId(StripePlanCatalogItemOptions plan)
  {
    ArgumentNullException.ThrowIfNull(plan);

    if (!string.IsNullOrWhiteSpace(plan.PriceId))
    {
      return plan.PriceId.Trim();
    }

    return plan.BillingInterval.Trim().ToLowerInvariant() switch
    {
      "month" or "monthly" => PriceMonthly.Trim(),
      "year" or "annual" or "yearly" => PriceAnnual.Trim(),
      _ => string.Empty
    };
  }
}

/// <summary>
/// Metadados estáticos de exibição e mapeamento de um plano de assinatura Stripe no catálogo do servidor (ADR-0049).
/// </summary>
public sealed class StripePlanCatalogItemOptions
{
  /// <summary>
  /// Código interno do plano no domínio LITURG (ex.: <c>liturg_mensal</c>, <c>liturg_anual</c>).
  /// </summary>
  public string PlanCode { get; set; } = string.Empty;

  /// <summary>
  /// Nome editorial exibido ao usuário no paywall e na tela de conta.
  /// </summary>
  public string DisplayName { get; set; } = string.Empty;

  /// <summary>
  /// Periodicidade de cobrança (<c>month</c> ou <c>year</c>).
  /// </summary>
  public string BillingInterval { get; set; } = "month";

  /// <summary>
  /// Valor de exibição em centavos (ex.: <c>1790</c> para R$ 17,90).
  /// </summary>
  public int AmountCents { get; set; }

  /// <summary>
  /// Código ISO-4217 da moeda de exibição (padrão <c>BRL</c>).
  /// </summary>
  public string Currency { get; set; } = "BRL";

  /// <summary>
  /// Identificador opcional do objeto Price na Stripe (<c>price_...</c>); quando vazio, utiliza <c>PriceMonthly</c>/<c>PriceAnnual</c>.
  /// </summary>
  public string PriceId { get; set; } = string.Empty;

  /// <summary>
  /// Dias de degustação específicos do plano; quando <c>null</c>, herda <see cref="StripeSubscriptionOptions.TrialDays"/>.
  /// </summary>
  public int? TrialDays { get; set; }

  /// <summary>
  /// Indica se o plano deve receber destaque visual no paywall (ex.: economia no plano anual).
  /// </summary>
  public bool IsHighlighted { get; set; }

  /// <summary>
  /// Indica se o plano está ativo para exibição e contratação.
  /// </summary>
  public bool Enabled { get; set; } = true;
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
