using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.JSInterop;

namespace Liturg.Web.Client.Services;

/// <summary>
/// Implementação Web (WASM) de <see cref="IAdService"/> que controla a elegibilidade e o carregamento
/// sob demanda do Google AdSense conforme a Política 10502938 e LGPD (ADR-0058).
/// </summary>
public sealed class WebAdService : IAdService
{
  private readonly IJSRuntime _jsRuntime;
  private readonly IAdSuppressionService _adSuppression;
  private readonly AdSenseOptions _options;
  private bool _hasAnalyticsConsent;
  private bool _isOnline = true;

  /// <summary>
  /// Cria a instância de <see cref="WebAdService"/> a partir da configuração e serviços da sessão Web.
  /// </summary>
  /// <param name="jsRuntime">Runtime JSInterop do navegador.</param>
  /// <param name="adSuppression">Serviço de supressão de anúncios para assinantes pagos.</param>
  /// <param name="configuration">Configuração do cliente Web (<c>AdSense</c>).</param>
  public WebAdService(
    IJSRuntime jsRuntime,
    IAdSuppressionService adSuppression,
    IConfiguration configuration)
  {
    _jsRuntime = jsRuntime;
    _adSuppression = adSuppression;
    _options = configuration.GetSection(AdSenseOptions.SectionName).Get<AdSenseOptions>() ?? new AdSenseOptions();
  }

  /// <inheritdoc />
  public bool IsWebHost => true;

  /// <inheritdoc />
  public bool IsOnline => _isOnline;

  /// <inheritdoc />
  public bool HasAnalyticsConsent => _hasAnalyticsConsent;

  /// <inheritdoc />
  public bool IsPremiumUser => _adSuppression.IsAdsSuppressed;

  /// <inheritdoc />
  public string? PublisherId => string.IsNullOrWhiteSpace(_options.PublisherId)
    ? null
    : _options.PublisherId.Trim();

  /// <inheritdoc />
  public bool CanShowWebAds =>
    IsWebHost
    && HasAnalyticsConsent
    && !IsPremiumUser
    && IsOnline
    && !string.IsNullOrWhiteSpace(PublisherId);

  /// <inheritdoc />
  public event Action? Changed;

  /// <inheritdoc />
  public string? ResolveSlotId(string slotKey) => _options.GetSlotId(slotKey);

  /// <inheritdoc />
  public bool CanRenderSlot(AdSlotEvaluationRequest request) =>
    AdEligibilityEvaluator.CanRenderSlot(
      IsWebHost,
      HasAnalyticsConsent,
      IsPremiumUser,
      IsOnline,
      PublisherId,
      ResolveSlotId(request.SlotKey),
      request);

  /// <inheritdoc />
  public async Task RefreshStateAsync(CancellationToken cancellationToken = default)
  {
    var previousConsent = _hasAnalyticsConsent;
    var previousOnline = _isOnline;

    try
    {
      var consent = await _jsRuntime.InvokeAsync<string>("liturgCookies.current", cancellationToken);
      _hasAnalyticsConsent = string.Equals(consent, "analytics", StringComparison.OrdinalIgnoreCase);
      _isOnline = await _jsRuntime.InvokeAsync<bool>("liturgAds.isOnline", cancellationToken);
    }
    catch (Exception ex) when (ex is JSException or InvalidOperationException)
    {
      // Em ambientes sem interop JS (ex.: pré-renderização ou testes), mantém estado conservador.
      _hasAnalyticsConsent = false;
    }

    if (previousConsent != _hasAnalyticsConsent || previousOnline != _isOnline)
    {
      Changed?.Invoke();
    }
  }

  /// <inheritdoc />
  public async Task RequestSlotRenderAsync(string slotElementId, CancellationToken cancellationToken = default)
  {
    if (!CanShowWebAds || string.IsNullOrWhiteSpace(slotElementId) || string.IsNullOrWhiteSpace(PublisherId))
    {
      return;
    }

    try
    {
      await _jsRuntime.InvokeVoidAsync(
        "liturgAds.requestSlot",
        cancellationToken,
        PublisherId,
        slotElementId);
    }
    catch (Exception ex) when (ex is JSException or InvalidOperationException)
    {
      // Ignora falhas transitórias de interop JS sem afetar a leitura.
    }
  }
}
