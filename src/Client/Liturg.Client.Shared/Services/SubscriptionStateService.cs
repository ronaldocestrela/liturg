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
  private readonly IOfflineSubscriptionSnapshotStore _offlineSnapshotStore;
  private readonly TimeProvider _timeProvider;
  private Task<Result<CurrentSubscriptionJson>>? _inFlightRefresh;
  private Task<Result<SubscriptionPlansJson>>? _inFlightPlans;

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
  /// <param name="offlineSnapshotStore">Armazenamento seguro opcional para persistir o snapshot da assinatura para validação offline de 7 dias (ADR-0057).</param>
  /// <param name="timeProvider">Provedor de relógio UTC opcional.</param>
  public SubscriptionStateService(
    AccountSessionService accountSession,
    SubscriptionsApiClient api,
    ISubscriptionPurchaseClient purchaseClient,
    IOfflineSubscriptionSnapshotStore? offlineSnapshotStore = null,
    TimeProvider? timeProvider = null)
  {
    _accountSession = accountSession ?? throw new ArgumentNullException(nameof(accountSession));
    _api = api ?? throw new ArgumentNullException(nameof(api));
    _purchaseClient = purchaseClient ?? throw new ArgumentNullException(nameof(purchaseClient));
    _offlineSnapshotStore = offlineSnapshotStore ?? new NullOfflineSubscriptionSnapshotStore();
    _timeProvider = timeProvider ?? TimeProvider.System;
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
  /// Último erro retornado ao consultar o status da assinatura, quando houver.
  /// </summary>
  public Error? LastError { get; private set; }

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
  /// Indica se o host utiliza o catálogo dinâmico de planos do servidor.
  /// </summary>
  public bool UsesServerPlanCatalog => _purchaseClient.UsesServerPlanCatalog;

  /// <summary>
  /// Indica se o catálogo de planos já foi consultado no servidor ao menos uma vez.
  /// </summary>
  public bool IsPlansLoaded { get; private set; }

  /// <summary>
  /// Indica se o servidor reportou que o checkout Web está habilitado.
  /// </summary>
  public bool IsWebCheckoutEnabled { get; private set; }

  /// <summary>
  /// Lista de planos de assinatura retornada pelo servidor (<c>GET /assinaturas/planos</c>).
  /// </summary>
  public IReadOnlyList<SubscriptionPlanItemJson> Plans { get; private set; } = [];

  /// <summary>
  /// Indica se a assinatura vigente está em período de carência (<c>GracePeriod</c>) após falha de cobrança.
  /// </summary>
  public bool IsGracePeriod => string.Equals(Status, "GracePeriod", StringComparison.OrdinalIgnoreCase);

  /// <summary>
  /// Indica se o host atual suporta iniciar o fluxo de assinatura.
  /// </summary>
  public bool CanStartSubscription =>
    _purchaseClient.IsSupported
    && (!_purchaseClient.UsesServerPlanCatalog || !IsPlansLoaded || (IsWebCheckoutEnabled && Plans.Count > 0));

  /// <summary>
  /// Carrega o catálogo público de planos de assinatura do servidor (<c>GET /assinaturas/planos</c>).
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com o catálogo de planos ou falha previsível.</returns>
  public async Task<Result<SubscriptionPlansJson>> LoadPlansAsync(CancellationToken ct)
  {
    var inFlight = _inFlightPlans;
    if (inFlight is not null)
    {
      try
      {
        return await inFlight.WaitAsync(ct);
      }
      catch (OperationCanceledException) when (ct.IsCancellationRequested)
      {
        return Result.Failure<SubscriptionPlansJson>(new Error(
          "subscriptions.cancelled",
          "Operação cancelada.",
          ErrorType.Validation));
      }
    }

    var task = LoadPlansCoreAsync(ct);
    _inFlightPlans = task;
    try
    {
      return await task;
    }
    finally
    {
      if (ReferenceEquals(_inFlightPlans, task))
      {
        _inFlightPlans = null;
      }
    }
  }

  private async Task<Result<SubscriptionPlansJson>> LoadPlansCoreAsync(CancellationToken ct)
  {
    var result = await _api.GetPlansAsync(ct);
    if (result.IsSuccess)
    {
      IsWebCheckoutEnabled = result.Value.IsWebCheckoutEnabled;
      Plans = result.Value.Plans ?? [];
      IsPlansLoaded = true;
      Changed?.Invoke();
    }

    return result;
  }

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

    var inFlight = _inFlightRefresh;
    if (inFlight is not null)
    {
      try
      {
        return await inFlight.WaitAsync(ct);
      }
      catch (OperationCanceledException) when (ct.IsCancellationRequested)
      {
        return Result.Failure<CurrentSubscriptionJson>(new Error(
          "subscriptions.cancelled",
          "Operação cancelada.",
          ErrorType.Validation));
      }
    }

    var refreshTask = RefreshCoreAsync(ct);
    _inFlightRefresh = refreshTask;
    try
    {
      return await refreshTask;
    }
    finally
    {
      if (ReferenceEquals(_inFlightRefresh, refreshTask))
      {
        _inFlightRefresh = null;
      }
    }
  }

  private async Task<Result<CurrentSubscriptionJson>> RefreshCoreAsync(CancellationToken ct)
  {
    var result = await _api.GetCurrentAsync(ct);
    if (result.IsSuccess)
    {
      await ApplyAsync(result.Value, ct);
      return result;
    }

    if (result.Error.Code == "subscriptions.cancelled" && ct.IsCancellationRequested)
    {
      return result;
    }

    if (result.Error.Code == "subscriptions.offline")
    {
      IsOffline = true;
      IsLoaded = true;
      LastError = result.Error;
      Changed?.Invoke();
    }
    else if (result.Error.ErrorType == ErrorType.Unauthorized)
    {
      ResetState(loaded: true);
    }
    else
    {
      IsOffline = false;
      IsLoaded = true;
      LastError = result.Error;
      Changed?.Invoke();
    }

    return result;
  }

  /// <summary>
  /// Inicia a contratação da assinatura no host atual (Web Checkout ou loja nativa) sem especificar plano.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Resultado indicando redirecionamento, ativação imediata ou falha previsível.</returns>
  public Task<Result<SubscriptionPurchaseOutcomeKind>> StartPurchaseAsync(CancellationToken ct) =>
    StartPurchaseAsync(planCode: null, returnPath: null, ct);

  /// <summary>
  /// Inicia a contratação da assinatura no host atual (Web Checkout ou loja nativa) para o plano escolhido
  /// e valida o recibo quando retornado localmente.
  /// </summary>
  /// <param name="planCode">Código do plano selecionado (ex.: <c>liturg_mensal</c> ou <c>liturg_anual</c>).</param>
  /// <param name="returnPath">Rota relativa interna de retorno pós-checkout (ex.: <c>/assistente</c>).</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Resultado indicando redirecionamento, ativação imediata ou falha previsível.</returns>
  public async Task<Result<SubscriptionPurchaseOutcomeKind>> StartPurchaseAsync(
    string? planCode,
    string? returnPath,
    CancellationToken ct)
  {
    if (!_accountSession.IsAuthenticated)
    {
      return Result.Failure<SubscriptionPurchaseOutcomeKind>(new Error(
        "subscriptions.unauthorized",
        "Entre na sua conta antes de assinar o plano LITURG.",
        ErrorType.Unauthorized));
    }

    var purchaseResult = await _purchaseClient.StartSubscriptionAsync(planCode, returnPath, ct);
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
      await ApplyAsync(result.Value, ct);
      return result;
    }

    if (!IsLoaded)
    {
      if (result.Error.Code == "subscriptions.offline")
      {
        IsOffline = true;
        IsLoaded = true;
        LastError = result.Error;
        Changed?.Invoke();
      }
      else if (result.Error.ErrorType == ErrorType.Unauthorized)
      {
        ResetState(loaded: true);
      }
      else
      {
        var fallback = await RefreshAsync(ct);
        if (fallback.IsFailure && !IsLoaded)
        {
          IsOffline = false;
          IsLoaded = true;
          LastError = result.Error;
          Changed?.Invoke();
        }
      }
    }

    return result;
  }

  /// <summary>
  /// Solicita uma URL temporária para abrir o Portal do Assinante (Stripe Customer Portal).
  /// </summary>
  /// <param name="returnPath">Rota relativa interna para retorno ao sair do portal (padrão <c>/conta</c>).</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com a URL HTTPS do portal ou falha previsível.</returns>
  public async Task<Result<string>> CreatePortalSessionAsync(string? returnPath, CancellationToken ct)
  {
    if (!_accountSession.IsAuthenticated)
    {
      return Result.Failure<string>(new Error(
        "subscriptions.unauthorized",
        "Entre na sua conta para gerenciar sua assinatura.",
        ErrorType.Unauthorized));
    }

    var result = await _api.CreatePortalSessionAsync(returnPath, ct);
    if (result.IsFailure)
    {
      return Result.Failure<string>(result.Error);
    }

    if (string.IsNullOrWhiteSpace(result.Value.PortalUrl))
    {
      return Result.Failure<string>(new Error(
        "subscriptions.invalid_response",
        "Não foi possível obter o endereço do portal de assinatura.",
        ErrorType.ExternalFailure));
    }

    return Result.Success(result.Value.PortalUrl);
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
    LastError = null;
    _ = PersistRevokedSnapshotSafeAsync();
    Changed?.Invoke();
  }

  private void OnAccountSessionChanged()
  {
    _inFlightRefresh = null;
    if (!_accountSession.IsAuthenticated)
    {
      ResetState(loaded: true);
    }
    else
    {
      IsLoaded = false;
      IsOffline = false;
      LastError = null;
      Changed?.Invoke();
    }
  }

  private async Task ApplyAsync(CurrentSubscriptionJson dto, CancellationToken ct)
  {
    HasActiveAccess = dto.HasActiveAccess;
    Status = dto.Status;
    Provider = dto.Provider;
    PlanCode = dto.PlanCode;
    CurrentPeriodEndUtc = dto.CurrentPeriodEndUtc;
    IsOffline = false;
    IsLoaded = true;
    LastError = null;

    try
    {
      await _offlineSnapshotStore.SaveAsync(
        new OfflineSubscriptionSnapshot(
          HasActiveSubscription: dto.HasActiveAccess,
          LastVerifiedAtUtc: _timeProvider.GetUtcNow(),
          SubscriptionExpiresAtUtc: dto.CurrentPeriodEndUtc),
        ct);
    }
    catch
    {
      // Não bloqueia a atualização de UI se o armazenamento seguro falhar no dispositivo.
    }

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
    LastError = null;
    _ = ClearSnapshotSafeAsync();
    Changed?.Invoke();
  }

  private async Task PersistRevokedSnapshotSafeAsync()
  {
    try
    {
      await _offlineSnapshotStore.SaveAsync(
        new OfflineSubscriptionSnapshot(
          HasActiveSubscription: false,
          LastVerifiedAtUtc: _timeProvider.GetUtcNow(),
          SubscriptionExpiresAtUtc: null),
        CancellationToken.None);
    }
    catch
    {
      // Melhor esforço.
    }
  }

  private async Task ClearSnapshotSafeAsync()
  {
    try
    {
      await _offlineSnapshotStore.ClearAsync(CancellationToken.None);
    }
    catch
    {
      // Melhor esforço.
    }
  }

  /// <inheritdoc />
  public void Dispose()
  {
    _accountSession.Changed -= OnAccountSessionChanged;
  }
}
