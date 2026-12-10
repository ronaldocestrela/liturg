using System.Text.RegularExpressions;

namespace Liturg.Modules.Subscriptions.Infrastructure.Providers.Stripe;

/// <summary>
/// Utilitário defensivo para mascarar credenciais Stripe em mensagens de diagnóstico e logs estruturados (ADR-0050).
/// </summary>
public static partial class StripeSecretRedactor
{
  /// <summary>
  /// Marcador substituto utilizado no lugar de qualquer segredo Stripe detectado.
  /// </summary>
  public const string RedactedPlaceholder = "[REDACTED_STRIPE_SECRET]";

  /// <summary>
  /// Remove padrões de chaves Stripe (<c>rk_live_*</c>, <c>rk_test_*</c>, <c>sk_live_*</c>, <c>sk_test_*</c> e <c>whsec_*</c>)
  /// de uma cadeia textual antes de sua gravação em logs ou telemetria.
  /// </summary>
  /// <param name="input">Texto potencialmente contendo detalhes de erro ou configuração.</param>
  /// <returns>Texto higienizado sem exposição de credenciais Stripe.</returns>
  public static string Redact(string? input)
  {
    if (string.IsNullOrEmpty(input))
    {
      return string.Empty;
    }

    return StripeSecretPattern().Replace(input, RedactedPlaceholder);
  }

  [GeneratedRegex(@"\b(?:(?:rk|sk)_(?:live|test)_[A-Za-z0-9]{8,}|whsec_[A-Za-z0-9_]{8,})\b", RegexOptions.CultureInvariant)]
  private static partial Regex StripeSecretPattern();
}
