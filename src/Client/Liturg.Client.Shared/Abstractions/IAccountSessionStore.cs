namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Sessão de conta no dispositivo (refresh persistente, access em memória).
/// </summary>
public interface IAccountSessionStore
{
  /// <summary>
  /// E-mail da conta ou nulo.
  /// </summary>
  string? Email { get; }

  /// <summary>
  /// Nome de exibição.
  /// </summary>
  string? DisplayName { get; }

  /// <summary>
  /// Access token atual.
  /// </summary>
  string? AccessToken { get; }

  /// <summary>
  /// Refresh token atual para renovação de sessão.
  /// </summary>
  string? RefreshToken { get; }

  /// <summary>
  /// Indica sessão ativa.
  /// </summary>
  bool IsAuthenticated { get; }

  /// <summary>
  /// Carrega refresh salvo e tenta renovar access.
  /// </summary>
  Task LoadAsync();

  /// <summary>
  /// Persiste sessão após login.
  /// </summary>
  Task SaveSessionAsync(
    string accessToken,
    string refreshToken,
    string email,
    string displayName);

  /// <summary>
  /// Limpa sessão.
  /// </summary>
  Task ClearAsync();

  /// <summary>
  /// Atualiza access após refresh.
  /// </summary>
  Task UpdateAccessAsync(string accessToken, string refreshToken);
}