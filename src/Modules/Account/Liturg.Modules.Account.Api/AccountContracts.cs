namespace Liturg.Modules.Account.Api;

/// <summary>
/// Corpo de cadastro.
/// </summary>
/// <param name="Email">E-mail.</param>
/// <param name="Password">Senha.</param>
/// <param name="DisplayName">Nome de exibição.</param>
public sealed record RegisterRequest(string Email, string Password, string DisplayName);

/// <summary>
/// Corpo de entrada.
/// </summary>
/// <param name="Email">E-mail.</param>
/// <param name="Password">Senha.</param>
public sealed record SignInRequest(string Email, string Password);

/// <summary>
/// Corpo de refresh.
/// </summary>
/// <param name="RefreshToken">Token opaco.</param>
public sealed record RefreshRequest(string RefreshToken);

/// <summary>
/// Corpo de entrada social.
/// </summary>
/// <param name="IdToken">Id token do provedor.</param>
public sealed record ExternalSignInRequest(string IdToken);

/// <summary>
/// Resposta de sessão.
/// </summary>
public sealed record SessionResponseContract(
  string AccessToken,
  string RefreshToken,
  int ExpiresInSeconds,
  string Email,
  string DisplayName);

/// <summary>
/// Corpo de senha.
/// </summary>
/// <param name="Password">Nova senha.</param>
public sealed record SetPasswordRequest(string Password);

/// <summary>
/// Favoritos.
/// </summary>
public sealed record FavoritesResponse(long Version, IReadOnlyList<string> PrayerIds);

/// <summary>
/// PUT favoritos.
/// </summary>
public sealed record FavoritesPutRequest(long Version, IReadOnlyList<string> PrayerIds);

/// <summary>
/// Preferências.
/// </summary>
public sealed record PreferencesResponse(long Version, string Appearance, decimal ReadingScale);

/// <summary>
/// PUT preferências.
/// </summary>
public sealed record PreferencesPutRequest(long Version, string Appearance, decimal ReadingScale);

/// <summary>
/// Progresso do terço.
/// </summary>
public sealed record RosaryProgressResponse(
  long Version,
  string RosaryKind,
  string MysterySet,
  int StepIndex,
  bool IsCompleted);

/// <summary>
/// PUT progresso.
/// </summary>
public sealed record RosaryProgressPutRequest(long Version, int StepIndex, bool IsCompleted);

/// <summary>
/// Conclusão.
/// </summary>
public sealed record CompletionEntryResponse(
  Guid Id,
  string RosaryKind,
  string MysterySet,
  DateTimeOffset CompletedAtUtc);

/// <summary>
/// Log de conclusões.
/// </summary>
public sealed record CompletionsResponse(long Version, IReadOnlyList<CompletionEntryResponse> Entries);

/// <summary>
/// POST conclusões.
/// </summary>
public sealed record CompletionsPostRequest(long Version, IReadOnlyList<CompletionEntryResponse> Entries);