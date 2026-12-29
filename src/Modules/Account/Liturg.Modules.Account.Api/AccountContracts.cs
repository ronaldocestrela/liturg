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
/// Metadado público de um provedor de login social disponível no servidor.
/// </summary>
/// <param name="Provider">Identificador do provedor (<c>google</c>, <c>microsoft</c> ou <c>apple</c>).</param>
/// <param name="Enabled">Indica se o provedor está habilitado para uso neste ambiente.</param>
/// <param name="ClientId">Identificador público OAuth (Client ID) quando habilitado; nunca inclui segredos.</param>
public sealed record ExternalProviderOptionContract(string Provider, bool Enabled, string? ClientId);

/// <summary>
/// Lista pública de provedores de login social suportados pela API.
/// </summary>
/// <param name="Providers">Provedores suportados e seus respectivos estados de configuração.</param>
public sealed record ExternalProvidersResponse(IReadOnlyList<ExternalProviderOptionContract> Providers);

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

/// <summary>
/// Registro individual de atividade devocional (leitura diária, oração feita ou dia concluído no Desafio da Bíblia).
/// </summary>
/// <param name="Id">Identificador único gerado no cliente.</param>
/// <param name="ActivityKind">Tipo da atividade (<c>LEITURA_DIARIA</c>, <c>ORACAO</c> ou <c>DESAFIO_BIBLIA</c>).</param>
/// <param name="ReferenceDate">Data civil de referência da atividade.</param>
/// <param name="ReferenceId">Identificador opcional do recurso associado (ex.: id da oração).</param>
/// <param name="Title">Título legível da atividade registrada.</param>
/// <param name="CompletedAtUtc">Instante de conclusão em UTC.</param>
public sealed record DevotionalActivityEntryContract(
  Guid Id,
  string ActivityKind,
  DateOnly ReferenceDate,
  string? ReferenceId,
  string Title,
  DateTimeOffset CompletedAtUtc);

/// <summary>
/// Log versionado de atividades devocionais sincronizadas.
/// </summary>
/// <param name="Version">Versão atual do documento.</param>
/// <param name="Entries">Entradas registradas em ordem cronológica.</param>
public sealed record DevotionalActivitiesResponse(
  long Version,
  IReadOnlyList<DevotionalActivityEntryContract> Entries);

/// <summary>
/// Requisição append-only para acrescentar atividades devocionais.
/// </summary>
/// <param name="Version">Versão conhecida pelo cliente.</param>
/// <param name="Entries">Entradas locais a mesclar.</param>
public sealed record DevotionalActivitiesPostRequest(
  long Version,
  IReadOnlyList<DevotionalActivityEntryContract> Entries);