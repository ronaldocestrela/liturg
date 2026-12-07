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

/// <summary>
/// Configuração pública de um provedor social retornada pela API.
/// </summary>
/// <param name="Provider">Identificador do provedor (<c>google</c>, <c>microsoft</c> ou <c>apple</c>).</param>
/// <param name="Enabled">Indica se o provedor está habilitado no ambiente.</param>
/// <param name="ClientId">Identificador público OAuth (Client ID) quando habilitado.</param>
public sealed record ExternalProviderOptionJson(string Provider, bool Enabled, string? ClientId);

/// <summary>
/// Resposta da listagem de provedores sociais.
/// </summary>
/// <param name="Providers">Provedores suportados e respectivos estados.</param>
public sealed record ExternalProvidersJson(List<ExternalProviderOptionJson> Providers);