using Liturg.Client.Shared.Abstractions;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Avaliador puro das regras de elegibilidade para exibição de anúncios segundo a Política Google AdSense 10502938 (ADR-0058).
/// </summary>
public static class AdEligibilityEvaluator
{
  /// <summary>
  /// Avalia se todas as pré-condições obrigatórias são satisfeitas para renderizar um slot de anúncio.
  /// </summary>
  /// <param name="isWebHost">Verdadeiro somente no host Web (WASM); falso no Mobile e SSR.</param>
  /// <param name="hasAnalyticsConsent">Verdadeiro quando o usuário concedeu consentimento LGPD para análise e anúncios.</param>
  /// <param name="isPremiumUser">Verdadeiro quando o usuário possui assinatura ativa.</param>
  /// <param name="isOnline">Verdadeiro quando o navegador está online.</param>
  /// <param name="publisherId">Identificador do editor no AdSense.</param>
  /// <param name="slotId">Identificador do bloco de anúncio configurado.</param>
  /// <param name="request">Contexto da página e do conteúdo.</param>
  /// <returns><c>true</c> apenas quando todas as condições forem verdadeiras.</returns>
  public static bool CanRenderSlot(
    bool isWebHost,
    bool hasAnalyticsConsent,
    bool isPremiumUser,
    bool isOnline,
    string? publisherId,
    string? slotId,
    AdSlotEvaluationRequest? request)
  {
    if (request is null)
    {
      return false;
    }

    return isWebHost
      && hasAnalyticsConsent
      && !isPremiumUser
      && isOnline
      && !request.IsPageOffline
      && request.IsContentLoaded
      && request.HasMeaningfulContent
      && AdRoutePolicy.IsRouteAllowed(request.CurrentPath)
      && !string.IsNullOrWhiteSpace(publisherId)
      && !string.IsNullOrWhiteSpace(slotId);
  }
}
