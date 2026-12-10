namespace Liturg.Tests.Unit.Architecture;

/// <summary>
/// Garante que os artefatos de produção, variáveis de ambiente, migrations, CI e runbooks da Fase 6 do gateway Stripe
/// respeitam as diretrizes de segurança e Go-Live (ADR-0050 e ADR-0051).
/// </summary>
public sealed class StripeDeploymentGuardTests
{
  private static readonly string RepositoryRoot = FindRepositoryRoot();

  /// <summary>
  /// Verifica que <c>docker-compose.prod.yml</c> repassa todas as variáveis <c>SUBSCRIPTIONS_STRIPE_*</c> e <c>WEB_PUBLIC_URL</c>
  /// ao container <c>api</c> sem segredos embutidos.
  /// </summary>
  [Fact]
  public void Production_compose_must_forward_all_stripe_environment_variables_without_hardcoded_secrets()
  {
    var composePath = Path.Combine(RepositoryRoot, "docker-compose.prod.yml");
    Assert.True(File.Exists(composePath), $"docker-compose.prod.yml ausente: {composePath}");

    var content = File.ReadAllText(composePath);

    Assert.Contains("Subscriptions__WebPublicUrl: ${WEB_PUBLIC_URL:?", content);
    Assert.Contains("Subscriptions__Stripe__Enabled: ${SUBSCRIPTIONS_STRIPE_ENABLED:-false}", content);
    Assert.Contains("Subscriptions__Stripe__ApiKey: ${SUBSCRIPTIONS_STRIPE_API_KEY:-}", content);
    Assert.Contains("Subscriptions__Stripe__SecretKey: ${SUBSCRIPTIONS_STRIPE_SECRET_KEY:-}", content);
    Assert.Contains("Subscriptions__Stripe__WebhookSecret: ${SUBSCRIPTIONS_STRIPE_WEBHOOK_SECRET:-}", content);
    Assert.Contains("Subscriptions__Stripe__WebhookToleranceSeconds: ${SUBSCRIPTIONS_STRIPE_WEBHOOK_TOLERANCE_SECONDS:-300}", content);
    Assert.Contains("Subscriptions__Stripe__PriceMonthly: ${SUBSCRIPTIONS_STRIPE_PRICE_MONTHLY:-}", content);
    Assert.Contains("Subscriptions__Stripe__PriceAnnual: ${SUBSCRIPTIONS_STRIPE_PRICE_ANNUAL:-}", content);
    Assert.Contains("Subscriptions__Stripe__TrialDays: ${SUBSCRIPTIONS_STRIPE_TRIAL_DAYS:-0}", content);
    Assert.Contains("Subscriptions__Stripe__AllowPromotionCodes: ${SUBSCRIPTIONS_STRIPE_ALLOW_PROMOTION_CODES:-true}", content);
    Assert.Contains("Subscriptions__Stripe__TaxEnabled: ${SUBSCRIPTIONS_STRIPE_TAX_ENABLED:-false}", content);
    Assert.Contains("Subscriptions__Stripe__PortalConfigurationId: ${SUBSCRIPTIONS_STRIPE_PORTAL_CONFIGURATION_ID:-}", content);

    Assert.DoesNotContain("rk_live_", content, StringComparison.Ordinal);
    Assert.DoesNotContain("sk_live_", content, StringComparison.Ordinal);
    Assert.DoesNotContain("whsec_", content, StringComparison.Ordinal);
  }

  /// <summary>
  /// Verifica que <c>.env.example</c> documenta todas as variáveis Stripe com segredos vazios e desabilitado por padrão.
  /// </summary>
  [Fact]
  public void Env_example_must_document_stripe_variables_with_empty_secrets()
  {
    var envExamplePath = Path.Combine(RepositoryRoot, ".env.example");
    Assert.True(File.Exists(envExamplePath), $".env.example ausente: {envExamplePath}");

    var values = new Dictionary<string, string>(StringComparer.Ordinal);
    foreach (var raw in File.ReadAllLines(envExamplePath))
    {
      var trimmed = raw.Trim();
      if (trimmed.Length == 0 || trimmed.StartsWith('#'))
      {
        continue;
      }

      var idx = trimmed.IndexOf('=');
      if (idx > 0)
      {
        values[trimmed[..idx].Trim()] = trimmed[(idx + 1)..].Trim();
      }
    }

    Assert.Equal("false", values["SUBSCRIPTIONS_STRIPE_ENABLED"]);
    Assert.Equal(string.Empty, values["SUBSCRIPTIONS_STRIPE_API_KEY"]);
    Assert.Equal(string.Empty, values["SUBSCRIPTIONS_STRIPE_WEBHOOK_SECRET"]);
    Assert.Equal("300", values["SUBSCRIPTIONS_STRIPE_WEBHOOK_TOLERANCE_SECONDS"]);
    Assert.Equal(string.Empty, values["SUBSCRIPTIONS_STRIPE_PRICE_MONTHLY"]);
    Assert.Equal(string.Empty, values["SUBSCRIPTIONS_STRIPE_PRICE_ANNUAL"]);
    Assert.Equal("0", values["SUBSCRIPTIONS_STRIPE_TRIAL_DAYS"]);
    Assert.Equal("true", values["SUBSCRIPTIONS_STRIPE_ALLOW_PROMOTION_CODES"]);
    Assert.Equal("false", values["SUBSCRIPTIONS_STRIPE_TAX_ENABLED"]);
    Assert.Equal(string.Empty, values["SUBSCRIPTIONS_STRIPE_PORTAL_CONFIGURATION_ID"]);
  }

  /// <summary>
  /// Verifica que o script de migrations, o CI e os guias operacionais de desenvolvimento e Go-Live da Stripe existem e estão alinhados.
  /// </summary>
  [Fact]
  public void Ci_migrations_and_stripe_operational_guides_must_exist()
  {
    var ciPath = Path.Combine(RepositoryRoot, ".github/workflows/ci-tests.yml");
    var ciContent = File.ReadAllText(ciPath);
    Assert.Contains("check-stripe-secrets.sh", ciContent);
    Assert.Contains("05-subscriptions.idempotent.sql", ciContent);

    var devGuidePath = Path.Combine(RepositoryRoot, "docs/subscriptions/guia-stripe-dev.md");
    Assert.True(File.Exists(devGuidePath), $"Guia Stripe dev ausente: {devGuidePath}");
    var devGuide = File.ReadAllText(devGuidePath);
    Assert.Contains("stripe listen --forward-to http://localhost:5001/assinaturas/webhooks/stripe", devGuide);
    Assert.Contains("stripe trigger invoice.payment_failed", devGuide);
    Assert.Contains("Liturg.Subscriptions", devGuide);

    var rolloutPath = Path.Combine(RepositoryRoot, "docs/subscriptions/rollout-checklist.md");
    Assert.True(File.Exists(rolloutPath), $"Checklist Go-Live Stripe ausente: {rolloutPath}");
    var rollout = File.ReadAllText(rolloutPath);
    Assert.Contains("2026-06-24.dahlia", rollout);
    Assert.Contains("05-subscriptions.idempotent.sql", rollout);
    Assert.Contains("SUBSCRIPTIONS_STRIPE_ENABLED", rollout);
    Assert.Contains("Passkey", rollout);
  }

  private static string FindRepositoryRoot()
  {
    var directory = new DirectoryInfo(AppContext.BaseDirectory);

    while (directory is not null)
    {
      if (File.Exists(Path.Combine(directory.FullName, "Liturg.slnx")))
      {
        return directory.FullName;
      }

      directory = directory.Parent;
    }

    throw new InvalidOperationException("Não foi possível localizar a raiz do repositório (Liturg.slnx).");
  }
}
