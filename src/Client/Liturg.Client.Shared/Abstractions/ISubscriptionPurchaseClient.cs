using Liturg.SharedKernel;

namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Resultado de uma tentativa de iniciar ou restaurar assinatura em um host cliente.
/// </summary>
public enum SubscriptionPurchaseOutcomeKind
{
  /// <summary>
  /// O usuário foi redirecionado para o checkout externo (ex.: Web/Stripe); a confirmação ocorrerá no retorno.
  /// </summary>
  RedirectedToCheckout,

  /// <summary>
  /// Um recibo ou token de compra foi obtido localmente e deve ser validado no servidor via <c>POST /assinaturas/recibos/verificar</c>.
  /// </summary>
  ReceiptAcquired
}

/// <summary>
/// Retorno estruturado de uma ação de compra ou restauração de assinatura.
/// </summary>
/// <param name="Kind">Natureza do desfecho obtido no host.</param>
/// <param name="Provider">Provedor de pagamento (<c>stripe</c>, <c>google-play</c> ou <c>apple-app-store</c>).</param>
/// <param name="ReceiptToken">Recibo ou token de compra quando <see cref="Kind"/> for <see cref="SubscriptionPurchaseOutcomeKind.ReceiptAcquired"/>.</param>
/// <param name="ProductId">Identificador opcional do produto na loja.</param>
public sealed record SubscriptionPurchaseOutcome(
  SubscriptionPurchaseOutcomeKind Kind,
  string Provider,
  string? ReceiptToken = null,
  string? ProductId = null);

/// <summary>
/// Contrato de plataforma para iniciar assinatura (checkout Web ou loja nativa Mobile) e restaurar compras existentes.
/// </summary>
public interface ISubscriptionPurchaseClient
{
  /// <summary>
  /// Indica se o fluxo de compra está habilitado e configurado no host atual.
  /// </summary>
  bool IsSupported { get; }

  /// <summary>
  /// Indica se o host utiliza o catálogo dinâmico de planos do servidor (<c>GET /assinaturas/planos</c>)
  /// para selecionar o plano antes de iniciar o checkout Web.
  /// </summary>
  bool UsesServerPlanCatalog => false;

  /// <summary>
  /// Inicia o fluxo de assinatura na plataforma atual.
  /// </summary>
  /// <param name="planCode">Código do plano selecionado (ex.: <c>liturg_mensal</c> ou <c>liturg_anual</c>), quando aplicável.</param>
  /// <param name="returnPath">Rota relativa interna de retorno pós-checkout (ex.: <c>/assistente</c> ou <c>/conta</c>).</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com o desfecho da compra ou falha previsível.</returns>
  Task<Result<SubscriptionPurchaseOutcome>> StartSubscriptionAsync(
    string? planCode,
    string? returnPath,
    CancellationToken ct);

  /// <summary>
  /// Tenta restaurar uma assinatura já adquirida na loja nativa (quando suportado pela plataforma).
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com o recibo obtido ou falha previsível.</returns>
  Task<Result<SubscriptionPurchaseOutcome>> RestoreSubscriptionAsync(CancellationToken ct);
}
