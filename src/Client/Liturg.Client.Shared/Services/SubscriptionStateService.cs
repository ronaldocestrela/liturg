using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Liturg.SharedKernel;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Gerencia o estado reativo da assinatura do usuário autenticado na interface do cliente (ADR-0034).
/// </summary>
public sealed class SubscriptionStateService : IDisposable
{
  private readonly AccountSessionService _accountSession;
  private readonly SubscriptionsApiClient _api;
  private readonly ISubscriptionPurchaseClient _purchaseClient;

  /// <summary>
  /// Evento disparado quando o estado da assinatura é atualizado.
  /// </summary>
  public event Action? Changed;

  /// <summary>
  /// Inicializa o serviço de estado de assinatura.
  /// </summary>
  /// <param name="accountSession">Serviço de sessão autenticada da conta.</param>
  /// <param name="api">Cliente HTTP do módulo de assinaturas.</param>
  /// <param name="purchaseClient">Abstração de compra específica da plataforma (Web/MAUI).</param>
  public SubscriptionStateService(
    AccountSessionService accountSession,
    SubscriptionsApiClient api,
    ISubscriptionPurchaseClient purchaseClient)
  {
    _accountSession = accountSession ?? throw new ArgumentNullException(nameof(accountSession));
    _api = api ?? throw new ArgumentNullException(nameof(api));
    _purchaseClient = purchaseClient ?? throw new ArgumentNullException(nameof(purchaseClient));
    _accountSession.Changed += OnAccountSessionChanged;
  }

  /// <summary>
  /// Indica se o status já foi consultado pelo menos uma vez para a sessão atual.
  /// </summary>
  public bool IsLoaded { get; private set; }

  /// <summary>
  /// Indica se o usuário possui assinatura ativa confirmada no servidor.
  /// </summary>
  public bool HasActiveAccess { get; private set; }

  /// <summary>
  /// Indica se a última consulta falhou por ausência de rede.
  /// </summary>
  public bool IsOffline { get; private set; }

  /// <summary>
  /// Estado textual da assinatura retornado pelo servidor (ex.: <c>Active</c>, <c>GracePeriod</c>).
  /// </summary>
  public string? Status { get; private set; }

  /// <summary>
  /// Provedor associado à assinatura atual.
  /// </summary>
  public string? Provider { get; private set; }

  /// <summary>
  /// Código do plano vigente.
  /// </summary>
  public string? PlanCode { get; private set; }

  /// <summary>
  /// Data e hora UTC de término do ciclo pago atual.
  /// </summary>
  public DateTimeOffset? CurrentPeriodEndUtc { get; private set; }

  /// <summary>
  /// Indica se o host atual suporta iniciar o fluxo de assinatura.
  /// </summary>
  public bool CanStartSubscription => _purchaseClient.IsSupported;

  /// <summary>
  /// Consulta novamente o status da assinatura no servidor.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Resultado com o estado atualizado ou falha previsível.</returns>
  public async Task<Result<CurrentSubscriptionJson>> RefreshAsync(CancellationToken ct)
  {
    if (!_accountSession.IsAuthenticated)
    {
      ResetState(loaded: true);
      return Result.Success(new CurrentSubscriptionJson(false, null, null, null, null, null));
    }

    var result = await _api.GetCurrentAsync(ct);
    if (result.IsSuccess)
    {
      Apply(result.Value);
      return result;
    }

    if (result.Error.Code == "subscriptions.offline")
    {
      IsOffline = true;
      IsLoaded = true;
      Changed?.Invoke();
    }
    else if (result.Error.ErrorType == ErrorType.Unauthorized)
    {
      ResetState(loaded: true);
    }

    return result;
  }

  /// <summary>
  /// Inicia a contratação da assinatura no host atual (Web Checkout ou loja nativa) e valida o recibo quando retornado localmente.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Resultado indicando redirecionamento, ativação imediata ou falha previsível.</returns>
  public async Task<Result<SubscriptionPurchaseOutcomeKind>> StartPurchaseAsync(CancellationToken ct)
  {
    if (!_accountSession.IsAuthenticated)
    {
      return Result.Failure<SubscriptionPurchaseOutcomeKind>(new Error(
        "subscriptions.unauthorized",
        "Entre na sua conta antes de assinar o plano LITURG.",
        ErrorType.Unauthorized));
    }

    var purchaseResult = await _purchaseClient.StartSubscriptionAsync(ct);
    if (purchaseResult.IsFailure)
    {
      return Result.Failure<SubscriptionPurchaseOutcomeKind>(purchaseResult.Error);
    }

    var outcome = purchaseResult.Value;
    if (outcome.Kind == SubscriptionPurchaseOutcomeKind.ReceiptAcquired)
    {
      var verifyResult = await VerifyReceiptAndRefreshAsync(
        outcome.Provider,
        outcome.ReceiptToken ?? string.Empty,
        outcome.ProductId,
        ct);
      if (verifyResult.IsFailure)
      {
        return Result.Failure<SubscriptionPurchaseOutcomeKind>(verifyResult.Error);
      }
    }

    return Result.Success(outcome.Kind);
  }

  /// <summary>
  /// Restaura assinatura na loja nativa (quando suportado) ou recarrega o status diretamente no servidor.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Resultado com o estado atualizado da assinatura.</returns>
  public async Task<Result<CurrentSubscriptionJson>> RestoreOrRefreshAsync(CancellationToken ct)
  {
    if (!_accountSession.IsAuthenticated)
    {
      return Result.Failure<CurrentSubscriptionJson>(new Error(
        "subscriptions.unauthorized",
        "Entre na sua conta para verificar sua assinatura.",
        ErrorType.Unauthorized));
    }

    var restoreResult = await _purchaseClient.RestoreSubscriptionAsync(ct);
    if (restoreResult.IsSuccess
        && restoreResult.Value.Kind == SubscriptionPurchaseOutcomeKind.ReceiptAcquired
        && !string.IsNullOrWhiteSpace(restoreResult.Value.ReceiptToken))
    {
      return await VerifyReceiptAndRefreshAsync(
        restoreResult.Value.Provider,
        restoreResult.Value.ReceiptToken,
        restoreResult.Value.ProductId,
        ct);
    }

    return await RefreshAsync(ct);
  }

  /// <summary>
  /// Valida um recibo ou ID de sessão de checkout no servidor e atualiza imediatamente o estado na interface.
  /// </summary>
  /// <param name="provider">Provedor (<c>stripe</c>, <c>google-play</c> ou <c>apple-app-store</c>).</param>
  /// <param name="receiptToken">Recibo ou identificador de sessão.</param>
  /// <param name="productId">Identificador opcional do produto/plano.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Resultado com a assinatura validada ou falha previsível.</returns>
  public async Task<Result<CurrentSubscriptionJson>> VerifyReceiptAndRefreshAsync(
    string provider,
    string receiptToken,
    string? productId,
    CancellationToken ct)
  {
    var result = await _api.VerifyReceiptAsync(provider, receiptToken, productId, ct);
    if (result.IsSuccess)
    {
      Apply(result.Value);
    }

    return result;
  }

  /// <summary>
  /// Marca imediatamente o acesso como inativo quando o backend retorna <c>403 Forbidden</c>,
  /// garantindo que o servidor permaneça a fonte única de verdade (ADR-0034).
  /// </summary>
  public void MarkAccessRevoked()
  {
    HasActiveAccess = false;
    IsLoaded = true;
    IsOffline = false;
    Changed?.Invoke();
  }

  private void OnAccountSessionChanged()
  {
    if (!_accountSession.IsAuthenticated)
    {
      ResetState(loaded: true);
    }
    else
    {
      IsLoaded = false;
      IsOffline = false;
      Changed?.Invoke();
    }
  }

  private void Apply(CurrentSubscriptionJson dto)
  {
    HasActiveAccess = dto.HasActiveAccess;
    Status = dto.Status;
    Provider = dto.Provider;
    PlanCode = dto.PlanCode;
    CurrentPeriodEndUtc = dto.CurrentPeriodEndUtc;
    IsOffline = false;
    IsLoaded = true;
    Changed?.Invoke();
  }

  private void ResetState(bool loaded)
  {
    HasActiveAccess = false;
    Status = null;
    Provider = null;
    PlanCode = null;
    CurrentPeriodEndUtc = null;
    IsOffline = false;
    IsLoaded = loaded;
    Changed?.Invoke();
  }

  /// <inheritdoc />
  public void Dispose()
  {
    _accountSession.Changed -= OnAccountSessionChanged;
  }
}
