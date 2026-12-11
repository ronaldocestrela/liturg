using Liturg.Client.Shared.Abstractions;
using Liturg.SharedKernel;

namespace Liturg.Mobile.Services;

/// <summary>
/// Ponte nativa extensível para bibliotecas de cobrança in-app (Google Play Billing no Android e StoreKit no iOS),
/// isolando o SDK da loja da lógica compartilhada do LITURG (ADR-0034 / ADR-0039).
/// </summary>
public interface INativeStoreBillingBridge
{
  /// <summary>
  /// Indica se a cobrança nativa da loja está configurada e pronta neste dispositivo.
  /// </summary>
  bool IsConfigured { get; }

  /// <summary>
  /// Executa o fluxo de assinatura na loja nativa e retorna o recibo/token de compra.
  /// </summary>
  /// <param name="provider">Identificador do provedor (<c>google-play</c> ou <c>apple-app-store</c>).</param>
  /// <param name="planCode">Código opcional do plano selecionado para mapear o SKU na loja nativa.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Recibo obtido na loja ou falha previsível.</returns>
  Task<Result<SubscriptionPurchaseOutcome>> PurchaseAsync(string provider, string? planCode, CancellationToken ct);

  /// <summary>
  /// Consulta compras ativas na loja nativa para restauração de assinatura.
  /// </summary>
  /// <param name="provider">Identificador do provedor (<c>google-play</c> ou <c>apple-app-store</c>).</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Recibo ativo localizado ou falha previsível.</returns>
  Task<Result<SubscriptionPurchaseOutcome>> RestoreAsync(string provider, CancellationToken ct);
}

/// <summary>
/// Implementação padrão quando os produtos nativos da loja ainda não estão habilitados no build atual.
/// </summary>
public sealed class NullNativeStoreBillingBridge : INativeStoreBillingBridge
{
  /// <inheritdoc />
  public bool IsConfigured => false;

  /// <inheritdoc />
  public Task<Result<SubscriptionPurchaseOutcome>> PurchaseAsync(string provider, string? planCode, CancellationToken ct) =>
    Task.FromResult(Result.Failure<SubscriptionPurchaseOutcome>(new Error(
      "subscriptions.native_billing_unconfigured",
      "As assinaturas pela loja deste dispositivo estarão disponíveis em breve.",
      ErrorType.ExternalFailure)));

  /// <inheritdoc />
  public Task<Result<SubscriptionPurchaseOutcome>> RestoreAsync(string provider, CancellationToken ct) =>
    Task.FromResult(Result.Failure<SubscriptionPurchaseOutcome>(new Error(
      "subscriptions.native_restore_unavailable",
      "Nenhuma compra local encontrada neste dispositivo.",
      ErrorType.NotFound)));
}

/// <summary>
/// Cliente MAUI de assinaturas que seleciona o provedor nativo (<c>google-play</c> ou <c>apple-app-store</c>)
/// e delega a obtenção do recibo à <see cref="INativeStoreBillingBridge"/> para validação no backend.
/// </summary>
public sealed class MauiSubscriptionPurchaseClient : ISubscriptionPurchaseClient
{
  private readonly INativeStoreBillingBridge _bridge;

  /// <summary>
  /// Inicializa o cliente de assinaturas mobile com a ponte nativa da loja.
  /// </summary>
  /// <param name="bridge">Ponte de cobrança in-app (Google Play Billing / StoreKit).</param>
  public MauiSubscriptionPurchaseClient(INativeStoreBillingBridge bridge)
  {
    _bridge = bridge ?? throw new ArgumentNullException(nameof(bridge));
  }

  /// <inheritdoc />
  public bool IsSupported => _bridge.IsConfigured;

  /// <inheritdoc />
  public bool UsesServerPlanCatalog => false;

  /// <inheritdoc />
  public Task<Result<SubscriptionPurchaseOutcome>> StartSubscriptionAsync(
    string? planCode,
    string? returnPath,
    CancellationToken ct)
  {
    var provider = ResolvePlatformProvider();
    return _bridge.PurchaseAsync(provider, planCode, ct);
  }

  /// <inheritdoc />
  public Task<Result<SubscriptionPurchaseOutcome>> RestoreSubscriptionAsync(CancellationToken ct)
  {
    var provider = ResolvePlatformProvider();
    return _bridge.RestoreAsync(provider, ct);
  }

  private static string ResolvePlatformProvider() =>
    DeviceInfo.Platform == DevicePlatform.iOS || DeviceInfo.Platform == DevicePlatform.MacCatalyst
      ? "apple-app-store"
      : "google-play";
}
