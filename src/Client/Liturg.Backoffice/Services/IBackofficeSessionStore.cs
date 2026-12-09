using Liturg.Backoffice.Contracts;

namespace Liturg.Backoffice.Services;

/// <summary>
/// Armazenamento escopado da sessão administrativa do Backoffice (tokens e perfil do operador).
/// </summary>
public interface IBackofficeSessionStore
{
  /// <summary>
  /// Indica se existe uma sessão administrativa autenticada em memória.
  /// </summary>
  bool IsAuthenticated { get; }

  /// <summary>
  /// Indica se a hidratação inicial a partir do navegador já foi executada.
  /// </summary>
  bool IsInitialized { get; }

  /// <summary>
  /// JWT administrativo vigente (<c>liturg-backoffice</c>), quando autenticado.
  /// </summary>
  string? AccessToken { get; }

  /// <summary>
  /// Refresh token rotativo do Backoffice, quando autenticado.
  /// </summary>
  string? RefreshToken { get; }

  /// <summary>
  /// Perfil do operador autenticado, quando disponível.
  /// </summary>
  BackofficeOperatorModel? Operator { get; }

  /// <summary>
  /// Evento disparado sempre que o estado da sessão muda.
  /// </summary>
  event Action? Changed;

  /// <summary>
  /// Carrega a sessão persistida no navegador (quando disponível).
  /// </summary>
  Task InitializeAsync(CancellationToken ct = default);

  /// <summary>
  /// Persiste uma sessão administrativa completa após login ou refresh.
  /// </summary>
  Task SaveAsync(BackofficeSessionModel session, CancellationToken ct = default);

  /// <summary>
  /// Atualiza o perfil do operador autenticado mantendo os tokens atuais.
  /// </summary>
  Task UpdateOperatorAsync(BackofficeOperatorModel operatorProfile, CancellationToken ct = default);

  /// <summary>
  /// Limpa a sessão administrativa da memória e do armazenamento do navegador.
  /// </summary>
  Task ClearAsync(CancellationToken ct = default);
}
