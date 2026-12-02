namespace Liturg.Client.Shared.ApiContracts;

/// <summary>
/// Resposta de autenticação da API de conta.
/// </summary>
public sealed record SessionJson(
  string AccessToken,
  string RefreshToken,
  int ExpiresInSeconds,
  string Email,
  string DisplayName);

/// <summary>
/// Favoritos sincronizados.
/// </summary>
public sealed record FavoritesJson(long Version, List<string> PrayerIds);

/// <summary>
/// Preferências sincronizadas.
/// </summary>
public sealed record PreferencesJson(long Version, string Appearance, decimal ReadingScale);

/// <summary>
/// Progresso do terço na conta.
/// </summary>
public sealed record RosaryProgressJson(
  long Version,
  string RosaryKind,
  string MysterySet,
  int StepIndex,
  bool IsCompleted);