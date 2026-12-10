using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Liturg.SharedKernel;
using Microsoft.Extensions.Configuration;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Cliente HTTP para consulta de assinatura atual e validação de recibos no módulo <c>Subscriptions</c>.
/// </summary>
public sealed class SubscriptionsApiClient
{
  private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(8);
  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  private readonly HttpClient _http;
  private readonly Uri _baseUri;
  private readonly IAccountSessionStore _session;

  /// <summary>
  /// Cria o cliente HTTP de assinaturas utilizando a URL base configurada em <c>Api:BaseUrl</c>.
  /// </summary>
  /// <param name="http">Cliente HTTP compartilhado.</param>
  /// <param name="configuration">Configuração contendo <c>Api:BaseUrl</c>.</param>
  /// <param name="session">Armazenamento da sessão autenticada para envio do token Bearer.</param>
  public SubscriptionsApiClient(HttpClient http, IConfiguration configuration, IAccountSessionStore session)
  {
    ArgumentNullException.ThrowIfNull(http);
    ArgumentNullException.ThrowIfNull(configuration);
    ArgumentNullException.ThrowIfNull(session);

    var baseUrl = configuration["Api:BaseUrl"]
      ?? throw new InvalidOperationException("Api:BaseUrl não configurada.");
    _http = http;
    _baseUri = new Uri(baseUrl.TrimEnd('/') + "/");
    _session = session;
  }

  /// <summary>
  /// Consulta o catálogo de planos disponíveis para contratação Web (<c>GET /assinaturas/planos</c>).
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com o catálogo de planos ou falha previsível.</returns>
  public async Task<Result<SubscriptionPlansJson>> GetPlansAsync(CancellationToken ct)
  {
    using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(_baseUri, "assinaturas/planos"));
    return await SendAsync<SubscriptionPlansJson>(
      request,
      "Não foi possível carregar os planos de assinatura no momento.",
      ct);
  }

  /// <summary>
  /// Solicita ao servidor a criação dinâmica de uma sessão de checkout recorrente (<c>POST /assinaturas/checkout</c>).
  /// </summary>
  /// <param name="planCode">Código do plano selecionado (ex.: <c>liturg_mensal</c> ou <c>liturg_anual</c>).</param>
  /// <param name="returnPath">Rota relativa interna de retorno pós-checkout (padrão <c>/assistente</c>).</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com a URL de checkout ou falha previsível.</returns>
  public async Task<Result<CheckoutSessionJson>> CreateCheckoutSessionAsync(
    string planCode,
    string? returnPath,
    CancellationToken ct)
  {
    if (!_session.IsAuthenticated || string.IsNullOrWhiteSpace(_session.AccessToken))
    {
      return Result.Failure<CheckoutSessionJson>(new Error(
        "subscriptions.unauthorized",
        "Entre na sua conta antes de assinar o plano LITURG.",
        ErrorType.Unauthorized));
    }

    if (string.IsNullOrWhiteSpace(planCode))
    {
      return Result.Failure<CheckoutSessionJson>(new Error(
        "subscriptions.plan_required",
        "Selecione um plano antes de continuar para o pagamento.",
        ErrorType.Validation));
    }

    using var request = CreateAuthenticatedRequest(HttpMethod.Post, "assinaturas/checkout");
    request.Content = JsonContent.Create(
      new CreateCheckoutSessionRequestJson(
        planCode.Trim(),
        string.IsNullOrWhiteSpace(returnPath) ? null : returnPath.Trim()),
      options: JsonOptions);

    return await SendAsync<CheckoutSessionJson>(
      request,
      "Não foi possível iniciar o checkout da assinatura no momento.",
      ct);
  }

  /// <summary>
  /// Consulta o estado atual da assinatura do usuário autenticado (<c>GET /assinaturas/atual</c>).
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com o estado da assinatura ou falha previsível.</returns>
  public async Task<Result<CurrentSubscriptionJson>> GetCurrentAsync(CancellationToken ct)
  {
    if (!_session.IsAuthenticated || string.IsNullOrWhiteSpace(_session.AccessToken))
    {
      return Result.Failure<CurrentSubscriptionJson>(new Error(
        "subscriptions.unauthorized",
        "Entre na sua conta para consultar sua assinatura.",
        ErrorType.Unauthorized));
    }

    using var request = CreateAuthenticatedRequest(HttpMethod.Get, "assinaturas/atual");
    return await SendAsync<CurrentSubscriptionJson>(request, "Não foi possível consultar o status da sua assinatura no momento.", ct);
  }

  /// <summary>
  /// Solicita ao servidor a criação de uma sessão no Portal do Assinante (<c>POST /assinaturas/portal</c>).
  /// </summary>
  /// <param name="returnPath">Rota relativa interna de retorno ao sair do portal (padrão <c>/conta</c>).</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com a URL do portal ou falha previsível.</returns>
  public async Task<Result<PortalSessionJson>> CreatePortalSessionAsync(
    string? returnPath,
    CancellationToken ct)
  {
    if (!_session.IsAuthenticated || string.IsNullOrWhiteSpace(_session.AccessToken))
    {
      return Result.Failure<PortalSessionJson>(new Error(
        "subscriptions.unauthorized",
        "Entre na sua conta para gerenciar sua assinatura.",
        ErrorType.Unauthorized));
    }

    using var request = CreateAuthenticatedRequest(HttpMethod.Post, "assinaturas/portal");
    request.Content = JsonContent.Create(
      new CreatePortalSessionRequestJson(string.IsNullOrWhiteSpace(returnPath) ? null : returnPath.Trim()),
      options: JsonOptions);

    return await SendAsync<PortalSessionJson>(
      request,
      "Não foi possível abrir o portal de gerenciamento da assinatura no momento.",
      ct);
  }

  /// <summary>
  /// Envia um recibo pós-compra ou ID de sessão de checkout para validação no servidor (<c>POST /assinaturas/recibos/verificar</c>).
  /// </summary>
  /// <param name="provider">Provedor (<c>stripe</c>, <c>google-play</c> ou <c>apple-app-store</c>).</param>
  /// <param name="receiptToken">Token de recibo ou identificador de sessão.</param>
  /// <param name="productId">Identificador opcional do produto/plano na loja.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com a assinatura sincronizada ou falha previsível.</returns>
  public async Task<Result<CurrentSubscriptionJson>> VerifyReceiptAsync(
    string provider,
    string receiptToken,
    string? productId,
    CancellationToken ct)
  {
    if (!_session.IsAuthenticated || string.IsNullOrWhiteSpace(_session.AccessToken))
    {
      return Result.Failure<CurrentSubscriptionJson>(new Error(
        "subscriptions.unauthorized",
        "Entre na sua conta antes de validar sua assinatura.",
        ErrorType.Unauthorized));
    }

    if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(receiptToken))
    {
      return Result.Failure<CurrentSubscriptionJson>(new Error(
        "subscriptions.receipt_invalid",
        "Recibo de assinatura inválido.",
        ErrorType.Validation));
    }

    using var request = CreateAuthenticatedRequest(HttpMethod.Post, "assinaturas/recibos/verificar");
    request.Content = JsonContent.Create(
      new VerifyReceiptRequestJson(provider.Trim(), receiptToken.Trim(), productId?.Trim()),
      options: JsonOptions);

    return await SendAsync<CurrentSubscriptionJson>(request, "Não foi possível validar sua assinatura no momento.", ct);
  }

  private async Task<Result<TResponse>> SendAsync<TResponse>(
    HttpRequestMessage request,
    string fallbackMessage,
    CancellationToken ct)
  {
    using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
    timeoutCts.CancelAfter(RequestTimeout);

    HttpResponseMessage response;
    try
    {
      response = await _http.SendAsync(request, timeoutCts.Token);
    }
    catch (OperationCanceledException) when (ct.IsCancellationRequested)
    {
      return Result.Failure<TResponse>(new Error(
        "subscriptions.cancelled",
        "Operação cancelada.",
        ErrorType.Validation));
    }
    catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
    {
      return Result.Failure<TResponse>(new Error(
        "subscriptions.offline",
        "Sem conexão com o servidor no momento.",
        ErrorType.ExternalFailure));
    }

    using (response)
    {
      if (response.IsSuccessStatusCode)
      {
        TResponse? payload;
        try
        {
          payload = await response.Content.ReadFromJsonAsync<TResponse>(JsonOptions, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
          return Result.Failure<TResponse>(new Error(
            "subscriptions.cancelled",
            "Operação cancelada.",
            ErrorType.Validation));
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
          return Result.Failure<TResponse>(new Error(
            "subscriptions.invalid_response",
            "Resposta inesperada do servidor ao consultar assinatura.",
            ErrorType.ExternalFailure));
        }

        return payload is not null
          ? Result.Success(payload)
          : Result.Failure<TResponse>(new Error(
              "subscriptions.invalid_response",
              "Resposta inesperada do servidor ao consultar assinatura.",
              ErrorType.ExternalFailure));
      }

      var problem = await TryReadProblemErrorAsync(response, ct);
      if (problem is { } parsedProblem)
      {
        return Result.Failure<TResponse>(parsedProblem);
      }

      return response.StatusCode switch
      {
        HttpStatusCode.Unauthorized => Result.Failure<TResponse>(new Error(
          "subscriptions.unauthorized",
          "Sua sessão expirou. Entre novamente na sua conta.",
          ErrorType.Unauthorized)),
        HttpStatusCode.Forbidden => Result.Failure<TResponse>(new Error(
          "subscriptions.forbidden",
          "Assinatura ativa necessária para acessar este recurso.",
          ErrorType.Forbidden)),
        HttpStatusCode.NotFound => Result.Failure<TResponse>(new Error(
          "subscriptions.not_found",
          "Assinatura ou cliente de cobrança não encontrado para esta conta.",
          ErrorType.NotFound)),
        HttpStatusCode.Conflict => Result.Failure<TResponse>(new Error(
          "subscriptions.conflict",
          fallbackMessage,
          ErrorType.Conflict)),
        HttpStatusCode.TooManyRequests => Result.Failure<TResponse>(new Error(
          "subscriptions.rate_limited",
          "Muitas tentativas em sequência. Aguarde um instante e tente novamente.",
          ErrorType.RateLimit)),
        HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity => Result.Failure<TResponse>(new Error(
          "subscriptions.validation",
          fallbackMessage,
          ErrorType.Validation)),
        _ => Result.Failure<TResponse>(new Error(
          "subscriptions.unavailable",
          fallbackMessage,
          ErrorType.ExternalFailure))
      };
    }
  }

  private HttpRequestMessage CreateAuthenticatedRequest(HttpMethod method, string relativeUrl)
  {
    var request = new HttpRequestMessage(method, new Uri(_baseUri, relativeUrl));
    if (!string.IsNullOrEmpty(_session.AccessToken))
    {
      request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _session.AccessToken);
    }

    return request;
  }

  private static async Task<Error?> TryReadProblemErrorAsync(HttpResponseMessage response, CancellationToken ct)
  {
    try
    {
      var raw = await response.Content.ReadAsStringAsync(ct);
      if (string.IsNullOrWhiteSpace(raw))
      {
        return null;
      }

      using var doc = JsonDocument.Parse(raw);
      var root = doc.RootElement;
      if (!root.TryGetProperty("code", out var codeEl))
      {
        return null;
      }

      var code = codeEl.GetString();
      if (string.IsNullOrWhiteSpace(code))
      {
        return null;
      }

      var message = root.TryGetProperty("title", out var titleEl) && !string.IsNullOrWhiteSpace(titleEl.GetString())
        ? titleEl.GetString()!
        : "Não foi possível concluir a operação de assinatura.";
      var errorType = root.TryGetProperty("errorType", out var typeEl)
        && Enum.TryParse<ErrorType>(typeEl.GetString(), ignoreCase: true, out var parsed)
          ? parsed
          : response.StatusCode switch
          {
            HttpStatusCode.Unauthorized => ErrorType.Unauthorized,
            HttpStatusCode.Forbidden => ErrorType.Forbidden,
            HttpStatusCode.NotFound => ErrorType.NotFound,
            HttpStatusCode.Conflict => ErrorType.Conflict,
            HttpStatusCode.TooManyRequests => ErrorType.RateLimit,
            _ => ErrorType.Validation
          };

      return new Error(code, message, errorType);
    }
    catch (JsonException)
    {
      return null;
    }
  }
}
