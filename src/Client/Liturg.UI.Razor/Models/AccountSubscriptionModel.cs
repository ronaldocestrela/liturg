namespace Liturg.UI.Razor.Models;

/// <summary>
/// Modelo imutável de estado do cartão de assinatura exibido na tela de Conta (<c>/conta</c>).
/// </summary>
/// <param name="IsLoaded">Indica se o status da assinatura já foi consultado para a sessão atual.</param>
/// <param name="IsOffline">Indica se a última consulta falhou por ausência de conexão.</param>
/// <param name="IsBusy">Indica se há uma operação de assinatura ou abertura do portal em andamento.</param>
/// <param name="HasActiveAccess">Indica se o usuário possui acesso pago ativo confirmado no servidor.</param>
/// <param name="Status">Estado atual do ciclo de vida (<c>Active</c>, <c>GracePeriod</c>, <c>Canceled</c>, <c>Expired</c>, <c>Revoked</c>) ou <c>null</c> quando nunca assinou.</param>
/// <param name="Provider">Provedor onde a assinatura foi contratada (<c>Stripe</c>, <c>GooglePlay</c>, <c>AppleAppStore</c> ou <c>Manual</c>).</param>
/// <param name="PlanCode">Código interno do plano contratado (ex.: <c>liturg_mensal</c>, <c>liturg_anual</c>).</param>
/// <param name="CurrentPeriodEndUtc">Data e hora em UTC de término do ciclo pago atual.</param>
/// <param name="CanStartSubscription">Indica se o host atual permite iniciar contratação de assinatura.</param>
/// <param name="ErrorMessage">Mensagem amigável de erro exibida no cartão de assinatura, quando houver.</param>
public sealed record AccountSubscriptionModel(
  bool IsLoaded = true,
  bool IsOffline = false,
  bool IsBusy = false,
  bool HasActiveAccess = false,
  string? Status = null,
  string? Provider = null,
  string? PlanCode = null,
  DateTimeOffset? CurrentPeriodEndUtc = null,
  bool CanStartSubscription = true,
  string? ErrorMessage = null);
