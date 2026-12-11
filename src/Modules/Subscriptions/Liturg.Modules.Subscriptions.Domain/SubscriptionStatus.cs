namespace Liturg.Modules.Subscriptions.Domain;

/// <summary>
/// Estados possíveis do ciclo de vida de uma assinatura no LITURG (ADR-0034).
/// </summary>
public enum SubscriptionStatus
{
  /// <summary>
  /// Assinatura vigente com cobrança em dia e acesso liberado.
  /// </summary>
  Active = 1,

  /// <summary>
  /// Assinatura em período de carência durante retentativa de cobrança, mantendo o acesso liberado.
  /// </summary>
  GracePeriod = 2,

  /// <summary>
  /// Renovação automática desativada; mantém acesso apenas até o término do ciclo já pago.
  /// </summary>
  Canceled = 3,

  /// <summary>
  /// Ciclo pago encerrado sem renovação; acesso negado.
  /// </summary>
  Expired = 4,

  /// <summary>
  /// Assinatura revogada imediatamente (estorno ou reembolso); acesso negado.
  /// </summary>
  Revoked = 5
}
