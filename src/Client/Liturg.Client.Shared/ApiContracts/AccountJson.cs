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

/// <summary>
/// Entrada de conclusão de terço sincronizada com a API.
/// </summary>
/// <param name="Id">Identificador único gerado no cliente.</param>
/// <param name="RosaryKind">Token do tipo de terço.</param>
/// <param name="MysterySet">Token do conjunto de mistérios.</param>
/// <param name="CompletedAtUtc">Instante da conclusão em UTC.</param>
public sealed record RosaryCompletionEntryJson(
  Guid Id,
  string RosaryKind,
  string MysterySet,
  DateTimeOffset CompletedAtUtc);

/// <summary>
/// Log versionado de conclusões de terço retornado pela API.
/// </summary>
/// <param name="Version">Versão atual do log no servidor.</param>
/// <param name="Entries">Entradas ordenadas por data de conclusão.</param>
public sealed record CompletionsJson(long Version, List<RosaryCompletionEntryJson> Entries);