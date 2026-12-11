namespace Liturg.Backoffice.Contracts;

/// <summary>
/// Requisição de login administrativo no Backoffice.
/// </summary>
/// <param name="Email">E-mail do operador administrativo.</param>
/// <param name="Password">Senha da conta.</param>
public sealed record BackofficeLoginRequest(string Email, string Password);

/// <summary>
/// Requisição de renovação ou revogação de refresh token administrativo.
/// </summary>
/// <param name="RefreshToken">Refresh token opaco do Backoffice.</param>
public sealed record BackofficeRefreshRequest(string RefreshToken);

/// <summary>
/// Perfil do operador administrativo autenticado.
/// </summary>
/// <param name="UserId">Identificador único do operador.</param>
/// <param name="Email">E-mail normalizado.</param>
/// <param name="DisplayName">Nome de exibição.</param>
/// <param name="Role">Papel administrativo (<c>Analyst</c>, <c>Support</c> ou <c>Admin</c>).</param>
public sealed record BackofficeOperatorModel(
  Guid UserId,
  string Email,
  string DisplayName,
  string Role);

/// <summary>
/// Sessão administrativa retornada por login ou refresh.
/// </summary>
/// <param name="AccessToken">JWT com audiência <c>liturg-backoffice</c>.</param>
/// <param name="RefreshToken">Refresh token opaco segregado do Backoffice.</param>
/// <param name="ExpiresInSeconds">Tempo de vida do access token em segundos.</param>
/// <param name="Operator">Perfil do operador autenticado.</param>
public sealed record BackofficeSessionModel(
  string AccessToken,
  string RefreshToken,
  int ExpiresInSeconds,
  BackofficeOperatorModel Operator);
