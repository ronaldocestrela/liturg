namespace Liturg.Modules.Subscriptions.Application.Contracts;

/// <summary>
/// Nomes de políticas de autorização públicas expostas pelo módulo Subscriptions para consumo por outros módulos.
/// </summary>
public static class SubscriptionPolicies
{
  /// <summary>
  /// Política que exige usuário autenticado com assinatura ativa verificada no servidor (ADR-0034).
  /// </summary>
  public const string RequireActiveSubscription = "RequireActiveSubscription";
}
