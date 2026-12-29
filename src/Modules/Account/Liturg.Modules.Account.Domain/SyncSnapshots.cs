namespace Liturg.Modules.Account.Domain;

/// <summary>
/// Favoritos sincronizados.
/// </summary>
/// <param name="Version">Versão do documento.</param>
/// <param name="PrayerIds">Ids estáveis de oração.</param>
public sealed record FavoriteSnapshot(long Version, IReadOnlyList<string> PrayerIds);

/// <summary>
/// Preferências sincronizadas (sem háptica).
/// </summary>
/// <param name="Version">Versão do documento.</param>
/// <param name="Appearance">Token de aparência: pergaminho, vigilia ou sistema.</param>
/// <param name="ReadingScale">Escala de leitura.</param>
public sealed record PreferenceSnapshot(long Version, string Appearance, decimal ReadingScale);

/// <summary>
/// Progresso de um roteiro de terço.
/// </summary>
/// <param name="Version">Versão do registro.</param>
/// <param name="RosaryKind">Token do tipo de terço.</param>
/// <param name="MysterySet">Token do conjunto de mistérios.</param>
/// <param name="StepIndex">Índice atual.</param>
/// <param name="IsCompleted">Terço concluído na última sessão.</param>
public sealed record RosaryProgressSnapshot(
  long Version,
  string RosaryKind,
  string MysterySet,
  int StepIndex,
  bool IsCompleted);

/// <summary>
/// Uma conclusão de terço.
/// </summary>
/// <param name="Id">Identificador gerado no cliente.</param>
/// <param name="RosaryKind">Tipo de terço.</param>
/// <param name="MysterySet">Conjunto de mistérios.</param>
/// <param name="CompletedAtUtc">Instante da conclusão em UTC.</param>
public sealed record RosaryCompletionEntry(
  Guid Id,
  string RosaryKind,
  string MysterySet,
  DateTimeOffset CompletedAtUtc);

/// <summary>
/// Log append-only de conclusões.
/// </summary>
/// <param name="Version">Versão do log.</param>
/// <param name="Entries">Entradas ordenadas por data.</param>
public sealed record RosaryCompletionLog(long Version, IReadOnlyList<RosaryCompletionEntry> Entries);

/// <summary>
/// Registro individual de uma atividade devocional concluída pelo usuário.
/// </summary>
/// <param name="Id">Identificador único gerado no cliente para mescla idempotente.</param>
/// <param name="ActivityKind">Tipo da atividade (<c>LEITURA_DIARIA</c>, <c>ORACAO</c> ou <c>DESAFIO_BIBLIA</c>).</param>
/// <param name="ReferenceDate">Data civil de referência da atividade (ex.: data da liturgia lida).</param>
/// <param name="ReferenceId">Identificador opcional do recurso associado (ex.: id da oração).</param>
/// <param name="Title">Título legível da atividade no momento do registro.</param>
/// <param name="CompletedAtUtc">Instante da conclusão em UTC.</param>
public sealed record DevotionalActivityEntry(
  Guid Id,
  string ActivityKind,
  DateOnly ReferenceDate,
  string? ReferenceId,
  string Title,
  DateTimeOffset CompletedAtUtc);

/// <summary>
/// Log append-only versionado de atividades devocionais do usuário.
/// </summary>
/// <param name="Version">Versão atual do log no servidor.</param>
/// <param name="Entries">Entradas ordenadas cronologicamente.</param>
public sealed record DevotionalActivityLog(long Version, IReadOnlyList<DevotionalActivityEntry> Entries);