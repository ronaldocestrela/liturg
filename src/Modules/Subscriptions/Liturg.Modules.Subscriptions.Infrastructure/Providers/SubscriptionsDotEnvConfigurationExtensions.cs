using Microsoft.Extensions.Configuration;

namespace Liturg.Modules.Subscriptions.Infrastructure.Providers;

/// <summary>
/// Extensões para carregar configurações sensíveis do módulo Subscriptions a partir do arquivo <c>.env</c> (ADR-0030 / ADR-0034).
/// </summary>
public static class SubscriptionsDotEnvConfigurationExtensions
{
  private static readonly IReadOnlyDictionary<string, string> EnvKeyMap =
    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
      ["WEB_PUBLIC_URL"] = "Subscriptions:WebPublicUrl",
      ["SUBSCRIPTIONS_STRIPE_ENABLED"] = "Subscriptions:Stripe:Enabled",
      ["SUBSCRIPTIONS_STRIPE_API_KEY"] = "Subscriptions:Stripe:ApiKey",
      ["SUBSCRIPTIONS_STRIPE_SECRET_KEY"] = "Subscriptions:Stripe:SecretKey",
      ["SUBSCRIPTIONS_STRIPE_WEBHOOK_SECRET"] = "Subscriptions:Stripe:WebhookSecret",
      ["SUBSCRIPTIONS_STRIPE_WEBHOOK_TOLERANCE_SECONDS"] = "Subscriptions:Stripe:WebhookToleranceSeconds",
      ["SUBSCRIPTIONS_STRIPE_PRICE_MONTHLY"] = "Subscriptions:Stripe:PriceMonthly",
      ["SUBSCRIPTIONS_STRIPE_PRICE_ANNUAL"] = "Subscriptions:Stripe:PriceAnnual",
      ["SUBSCRIPTIONS_STRIPE_TRIAL_DAYS"] = "Subscriptions:Stripe:TrialDays",
      ["SUBSCRIPTIONS_STRIPE_ALLOW_PROMOTION_CODES"] = "Subscriptions:Stripe:AllowPromotionCodes",
      ["SUBSCRIPTIONS_STRIPE_TAX_ENABLED"] = "Subscriptions:Stripe:TaxEnabled",
      ["SUBSCRIPTIONS_STRIPE_PORTAL_CONFIGURATION_ID"] = "Subscriptions:Stripe:PortalConfigurationId",
      ["SUBSCRIPTIONS_GOOGLE_PLAY_ENABLED"] = "Subscriptions:GooglePlay:Enabled",
      ["SUBSCRIPTIONS_GOOGLE_PLAY_PACKAGE_NAME"] = "Subscriptions:GooglePlay:PackageName",
      ["SUBSCRIPTIONS_GOOGLE_PLAY_ACCESS_TOKEN"] = "Subscriptions:GooglePlay:AccessToken",
      ["SUBSCRIPTIONS_GOOGLE_PLAY_WEBHOOK_SECRET"] = "Subscriptions:GooglePlay:WebhookSecret",
      ["SUBSCRIPTIONS_APPLE_ENABLED"] = "Subscriptions:AppleAppStore:Enabled",
      ["SUBSCRIPTIONS_APPLE_BUNDLE_ID"] = "Subscriptions:AppleAppStore:BundleId",
      ["SUBSCRIPTIONS_APPLE_API_BEARER_TOKEN"] = "Subscriptions:AppleAppStore:ApiBearerToken",
      ["SUBSCRIPTIONS_APPLE_WEBHOOK_SECRET"] = "Subscriptions:AppleAppStore:WebhookSecret"
    };

  /// <summary>
  /// Carrega credenciais de provedores de assinatura do arquivo <c>.env</c> encontrado a partir do diretório informado.
  /// Variáveis já presentes no ambiente do processo têm precedência sobre o arquivo <c>.env</c>.
  /// </summary>
  /// <param name="builder">Construtor de configuração da aplicação.</param>
  /// <param name="startDirectory">Diretório inicial para busca do arquivo <c>.env</c>.</param>
  /// <returns>O próprio <see cref="IConfigurationBuilder"/> para encadeamento.</returns>
  public static IConfigurationBuilder AddSubscriptionsDotEnv(
    this IConfigurationBuilder builder,
    string? startDirectory = null)
  {
    var envPath = FindDotEnvFile(startDirectory ?? Directory.GetCurrentDirectory());
    if (envPath is null)
    {
      return builder;
    }

    var parsed = ParseToSubscriptionSettings(File.ReadAllText(envPath));
    var filtered = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

    foreach (var (configKey, value) in parsed)
    {
      var processEnvKey = configKey.Replace(":", "__", StringComparison.Ordinal);
      if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(processEnvKey)))
      {
        filtered[configKey] = value;
      }
    }

    if (filtered.Count > 0)
    {
      builder.AddInMemoryCollection(filtered);
    }

    return builder;
  }

  /// <summary>
  /// Converte o conteúdo textual de um arquivo <c>.env</c> nas chaves <c>Subscriptions:*</c>.
  /// </summary>
  /// <param name="content">Conteúdo do arquivo <c>.env</c>.</param>
  /// <returns>Dicionário mapeado para as chaves de configuração do módulo Subscriptions.</returns>
  public static Dictionary<string, string?> ParseToSubscriptionSettings(string content)
  {
    var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
    if (string.IsNullOrWhiteSpace(content))
    {
      return result;
    }

    using var reader = new StringReader(content);
    while (reader.ReadLine() is { } rawLine)
    {
      var line = rawLine.Trim();
      if (line.Length == 0 || line.StartsWith('#'))
      {
        continue;
      }

      if (line.StartsWith("export ", StringComparison.OrdinalIgnoreCase))
      {
        line = line["export ".Length..].TrimStart();
      }

      var separatorIndex = line.IndexOf('=');
      if (separatorIndex <= 0)
      {
        continue;
      }

      var key = line[..separatorIndex].Trim();
      if (!EnvKeyMap.TryGetValue(key, out var targetConfigKey))
      {
        continue;
      }

      var value = Unquote(line[(separatorIndex + 1)..].Trim());
      if (string.IsNullOrWhiteSpace(value))
      {
        continue;
      }

      result[targetConfigKey] = value;
    }

    return result;
  }

  private static string Unquote(string value)
  {
    if (value.Length >= 2
        && ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\'')))
    {
      return value[1..^1];
    }

    return value;
  }

  private static string? FindDotEnvFile(string startDirectory)
  {
    var directory = new DirectoryInfo(startDirectory);
    while (directory is not null)
    {
      var candidate = Path.Combine(directory.FullName, ".env");
      if (File.Exists(candidate))
      {
        return candidate;
      }

      if (File.Exists(Path.Combine(directory.FullName, "Liturg.slnx")))
      {
        return null;
      }

      directory = directory.Parent;
    }

    return null;
  }
}
